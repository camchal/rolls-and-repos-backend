#!/usr/bin/env python3
"""
Calibration sampler - rebuilds the CalibrationTable ceilings (Cmax) from real data.

WHAT IT DOES
  1. Discovers currently-active developers from GitHub's public Events firehose
     (GET /events), skipping bots and (via the profile fetch) organizations.
  2. Measures each one with the SAME seven metrics the backend uses, mirroring
     src/Infrastructure/GitHub/GitHubResponseMapper.cs exactly (account age, longest
     streak, top-100 stars, distinct languages, contributions, engagement, followers)
     so the calibration matches what the app actually scores.
  3. Filters throwaways/inactive (User only, age > 30d, some real activity).
  4. Writes the raw sample and PROPOSES a v2 CalibrationTable - it does not edit any
     source. You review before it ships (a ceiling change bumps CalibrationVersion).

RATE LIMITS (public data, your own token)
  Sequential requests only, a fixed delay between them, a User-Agent header, and it
  watches X-RateLimit-Remaining / Retry-After and backs off - well under the 5,000/hr
  REST and 5,000-point/hr GraphQL ceilings. Ctrl-C saves the partial sample.

USAGE
  GITHUB_TOKEN=... python3 calibrate.py [--target 500] [--delay 3.0]
  (with no token in the env it reads dotnet user-secrets GitHub:Token)
"""

import argparse
import json
import math
import os
import socket
import subprocess
import sys
import time
import urllib.error
import urllib.request
from datetime import datetime, timezone
from pathlib import Path

API = "https://api.github.com"
GRAPHQL = "https://api.github.com/graphql"
UA = "rolls-and-repos-calibrate"
OUT_DIR = Path(__file__).resolve().parent
BOT_MARKERS = ("[bot]", "-bot", "dependabot", "renovate", "github-actions")

# The seven metrics the backend normalises, in CalibrationTable order.
METRICS = [
    "Contributions", "DistinctLanguages", "AccountAgeDays",
    "LongestStreakDays", "StarsTop100", "Engagement", "Followers",
]

PROFILE_QUERY = """
query($login: String!, $from: DateTime!, $to: DateTime!) {
  repositoryOwner(login: $login) {
    __typename
    ... on User {
      createdAt
      followers { totalCount }
      contributionsCollection(from: $from, to: $to) {
        totalPullRequestContributions
        totalPullRequestReviewContributions
        totalIssueContributions
        contributionCalendar {
          totalContributions
          weeks { contributionDays { date contributionCount } }
        }
      }
      repositories(first: 100, ownerAffiliations: OWNER, isFork: false,
                   orderBy: {field: STARGAZERS, direction: DESC}) {
        nodes { stargazerCount primaryLanguage { name } }
      }
    }
  }
}
"""


def load_token() -> str:
    for var in ("GITHUB_TOKEN", "GitHub__Token"):
        if os.environ.get(var):
            return os.environ[var]
    # Fall back to the backend's dev user-secrets (GitHub:Token).
    api = OUT_DIR.parents[1] / "src" / "Api"
    try:
        out = subprocess.run(
            ["dotnet", "user-secrets", "list", "--project", str(api)],
            capture_output=True, text=True, check=True,
        ).stdout
        for line in out.splitlines():
            if line.startswith("GitHub:Token"):
                return line.split("=", 1)[1].strip()
    except Exception:
        pass
    sys.exit("No token. Set GITHUB_TOKEN or add GitHub:Token to user-secrets.")


class Client:
    """Sequential, rate-limit-aware GitHub client. Never runs requests concurrently."""

    def __init__(self, token: str, delay: float):
        self.token = token
        self.delay = delay
        self.calls = 0

    def _headers(self) -> dict:
        return {
            "Authorization": f"Bearer {self.token}",
            "User-Agent": UA,
            "Accept": "application/vnd.github+json",
        }

    def _respect_limits(self, headers) -> None:
        # Back off before we ever hit the ceiling.
        remaining = headers.get("X-RateLimit-Remaining")
        reset = headers.get("X-RateLimit-Reset")
        if remaining is not None and reset is not None and int(remaining) < 50:
            wait = max(0, int(reset) - int(time.time())) + 2
            print(f"  rate limit low ({remaining} left) - sleeping {wait}s", flush=True)
            time.sleep(wait)

    def _pace(self) -> None:
        time.sleep(self.delay)

    # Transient network failures - a timed-out or dropped connection skips one profile,
    # never crashes the run.
    NETWORK_ERRORS = (urllib.error.URLError, socket.timeout, TimeoutError, OSError, ValueError)

    def get(self, url: str):
        self.calls += 1
        req = urllib.request.Request(url, headers=self._headers())
        try:
            # nosemgrep: python.lang.security.audit.dynamic-urllib-use-detected -- offline dev tool; url is the GitHub API, built here, never user-controlled.
            with urllib.request.urlopen(req, timeout=30) as r:
                body = json.load(r)
                self._respect_limits(r.headers)
                self._pace()
                return body
        except urllib.error.HTTPError as e:
            self._handle_http_error(e)
            return None
        except self.NETWORK_ERRORS:
            time.sleep(self.delay)
            return None

    def graphql(self, query: str, variables: dict):
        self.calls += 1
        payload = json.dumps({"query": query, "variables": variables}).encode()
        req = urllib.request.Request(GRAPHQL, data=payload, headers={**self._headers(), "Content-Type": "application/json"})
        try:
            # nosemgrep: python.lang.security.audit.dynamic-urllib-use-detected -- offline dev tool; url is the GitHub API, built here, never user-controlled.
            with urllib.request.urlopen(req, timeout=30) as r:
                body = json.load(r)
                self._respect_limits(r.headers)
                self._pace()
                return body
        except urllib.error.HTTPError as e:
            self._handle_http_error(e)
            return None
        except self.NETWORK_ERRORS:
            time.sleep(self.delay)
            return None

    def _handle_http_error(self, e: urllib.error.HTTPError) -> None:
        # Honour Retry-After (secondary limits) / reset; otherwise a short pause and skip.
        retry = e.headers.get("Retry-After")
        reset = e.headers.get("X-RateLimit-Reset")
        if e.code in (403, 429):
            if retry:
                wait = int(retry) + 1
            elif reset:
                wait = max(0, int(reset) - int(time.time())) + 2
            else:
                wait = 60
            print(f"  {e.code} rate-limited - sleeping {wait}s", flush=True)
            time.sleep(wait)
        else:
            time.sleep(self.delay)


def is_botlike(login: str) -> bool:
    low = login.lower()
    return any(m in low for m in BOT_MARKERS)


def longest_streak(calendar: dict) -> int:
    """Longest run of consecutive days with any contribution - mirrors GitHubResponseMapper."""
    longest = current = 0
    for week in calendar.get("weeks") or []:
        for day in week.get("contributionDays") or []:
            if day.get("contributionCount", 0) > 0:
                current += 1
                longest = max(longest, current)
            else:
                current = 0
    return longest


def measure(owner: dict, now: datetime):
    """Project a GraphQL User node into the seven metrics (mirrors the backend mapper)."""
    if not owner or owner.get("__typename") != "User":
        return None
    created = owner.get("createdAt")
    if not created:
        return None
    created_dt = datetime.fromisoformat(created.replace("Z", "+00:00"))
    age_days = max(0, (now - created_dt).days)

    contrib = owner.get("contributionsCollection") or {}
    cal = contrib.get("contributionCalendar") or {}
    repos = (owner.get("repositories") or {}).get("nodes") or []

    langs = {r["primaryLanguage"]["name"] for r in repos if r.get("primaryLanguage")}
    stars = sum(r.get("stargazerCount", 0) for r in repos)
    engagement = (
        contrib.get("totalPullRequestContributions", 0)
        + contrib.get("totalPullRequestReviewContributions", 0)
        + contrib.get("totalIssueContributions", 0)
    )
    return {
        "Contributions": cal.get("totalContributions", 0),
        "DistinctLanguages": len(langs),
        "AccountAgeDays": age_days,
        "LongestStreakDays": longest_streak(cal),
        "StarsTop100": stars,
        "Engagement": engagement,
        "Followers": (owner.get("followers") or {}).get("totalCount", 0),
    }


# No human makes six-figure contributions in a year - above this is automation/spam that
# skews the ceilings, so we exclude it (the same "ruled out bots" spirit as the original).
AUTOMATION_CONTRIB_CAP = 100_000


def is_active(m: dict) -> bool:
    """Rule out throwaways/inactive/automation: real age, some real footprint, human-scale."""
    if m["AccountAgeDays"] <= 30 or m["Contributions"] >= AUTOMATION_CONTRIB_CAP:
        return False
    return m["Contributions"] > 0 or m["StarsTop100"] > 0 or m["Followers"] > 0


def discover(client: Client, seen: set, queue: list) -> int:
    """Poll a few pages of the public Events firehose for fresh human logins."""
    added = 0
    for page in range(1, 4):  # /events exposes ~300 events total (3 x 100)
        events = client.get(f"{API}/events?per_page=100&page={page}")
        if not events:
            break
        for ev in events:
            login = (ev.get("actor") or {}).get("login")
            if login and login not in seen and not is_botlike(login):
                seen.add(login)
                queue.append(login)
                added += 1
    return added


def percentile(sorted_vals, p):
    if not sorted_vals:
        return 0
    k = (len(sorted_vals) - 1) * (p / 100)
    lo, hi = math.floor(k), math.ceil(k)
    if lo == hi:
        return sorted_vals[int(k)]
    return sorted_vals[lo] + (sorted_vals[hi] - sorted_vals[lo]) * (k - lo)


def cmax_for_p99_score19(p99: float) -> int:
    """The ceiling that makes the p99 value score ~19 (matches the v1-pilot method)."""
    if p99 <= 0:
        return 1
    f = (19 - 3) / 17  # score 19 on the 3..20 curve
    return max(1, round(10 ** (math.log10(1 + p99) / f) - 1))


def analyse(sample, now):
    """Per-metric distribution + a proposed ceiling for each."""
    rows = {}
    # Account age and streak are hard-bounded, so their ceilings are real caps, not
    # percentiles: age at GitHub's own age, streak at the 1-year contribution window.
    github_max_age = (now - datetime(2008, 4, 10, tzinfo=timezone.utc)).days
    bounded = {"AccountAgeDays": github_max_age, "LongestStreakDays": 365}
    for metric in METRICS:
        vals = sorted(s[metric] for s in sample)
        pcts = {p: round(percentile(vals, p), 1) for p in (50, 75, 90, 95, 99)}
        if metric in bounded:
            cmax, why = bounded[metric], "hard cap (bounded metric)"
        else:
            cmax, why = cmax_for_p99_score19(pcts[99]), "p99 → score ~19"
        rows[metric] = {"n": len(vals), "min": vals[0], "max": vals[-1], "pcts": pcts, "cmax": cmax, "why": why}
    return rows


def write_proposal(rows, sample, calls):
    (OUT_DIR / "sample.json").write_text(json.dumps(sample, indent=2))
    version = "v2-" + datetime.now().strftime("%Y%m%d")
    lines = [
        f"# Proposed calibration ({version})", "",
        f"Sampled **{len(sample)}** active developers from the Events firehose "
        f"in **{calls}** API calls. Metrics mirror `GitHubResponseMapper`.", "",
        "| Metric | n | min | p50 | p90 | p95 | p99 | max | **proposed Cmax** | basis |",
        "|---|---|---|---|---|---|---|---|---|---|",
    ]
    for m in METRICS:
        r = rows[m]
        p = r["pcts"]
        lines.append(
            f"| {m} | {r['n']} | {r['min']} | {p[50]} | {p[90]} | {p[95]} | {p[99]} | {r['max']} | "
            f"**{r['cmax']:,}** | {r['why']} |"
        )
    lines += ["", "## Ready-to-paste ceilings (`CalibrationTable.cs`)", "", "```csharp",
              f'CalibrationVersion = "{version}",', "Cmax = new Dictionary<Metric, int>", "{"]
    for m in METRICS:
        lines.append(f"    [Metric.{m}]{' ' * (18 - len(m))}= {rows[m]['cmax']:_},")
    lines += ["},", "```", ""]
    (OUT_DIR / "proposed-calibration.md").write_text("\n".join(lines))
    return version


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--target", type=int, default=500)
    ap.add_argument("--delay", type=float, default=3.0)
    args = ap.parse_args()

    client = Client(load_token(), args.delay)
    now = datetime.now(timezone.utc)
    frm = now.replace(year=now.year - 1).isoformat()
    to = now.isoformat()

    seen, queue, sample = set(), [], []
    # Resume from a prior checkpoint so a network blip doesn't cost the whole run.
    checkpoint = OUT_DIR / "sample.json"
    if checkpoint.exists():
        try:
            sample = json.loads(checkpoint.read_text())
            seen.update(s["login"] for s in sample)
            print(f"Resuming from {len(sample)} checkpointed devs.", flush=True)
        except Exception:
            sample = []
    print(f"Collecting {args.target} active devs at ~{args.delay}s/request…", flush=True)
    try:
        while len(sample) < args.target:
            if not queue:
                if discover(client, seen, queue) == 0:
                    print("  events firehose gave no new logins; stopping early", flush=True)
                    break
            login = queue.pop(0)
            body = client.graphql(PROFILE_QUERY, {"login": login, "from": frm, "to": to})
            if not body:
                continue
            m = measure((body.get("data") or {}).get("repositoryOwner"), now)
            if m and is_active(m):
                m["login"] = login
                sample.append(m)
                if len(sample) % 25 == 0:
                    print(f"  {len(sample)}/{args.target}  ({client.calls} calls)", flush=True)
                if len(sample) % 50 == 0:  # checkpoint so a long run can't lose data
                    (OUT_DIR / "sample.json").write_text(json.dumps(sample, indent=2))
    except KeyboardInterrupt:
        print("\ninterrupted - writing partial sample", flush=True)

    if not sample:
        sys.exit("No devs sampled.")
    rows = analyse(sample, now)
    version = write_proposal(rows, sample, client.calls)
    print(f"\nDone: {len(sample)} devs, {client.calls} API calls.")
    print(f"Wrote {OUT_DIR/'sample.json'} and {OUT_DIR/'proposed-calibration.md'} ({version}).")
    for m in METRICS:
        r = rows[m]
        print(f"  {m:<18} p50={r['pcts'][50]:<8} p99={r['pcts'][99]:<10} → Cmax={r['cmax']:,} ({r['why']})")


if __name__ == "__main__":
    main()
