# Calibration sampler

Rebuilds the `CalibrationTable` ceilings (`Cmax`) from real GitHub data, so scores
reflect how active developers actually look (FR-014). This is the tooling behind the
`v2-firehose` calibration.

## What it does

1. **Discovers** currently-active developers from GitHub's public Events firehose
   (`GET /events`), skipping bots and (via the profile fetch) organizations.
2. **Measures** each one with the *same* seven metrics the backend uses - it mirrors
   `src/Infrastructure/GitHub/GitHubResponseMapper.cs` exactly (account age, longest
   streak, top-100 stars, distinct languages, contributions, engagement, followers), so
   the calibration matches what the app actually scores.
3. **Filters** throwaways/inactive/automation (User only, age > 30d, real footprint, and
   drops the six-figure-contribution automation accounts that pollute the tails).
4. **Proposes** a new `CalibrationTable`: each *unbounded* ceiling anchored at the sample
   `p95 → score ~19`; **account age + longest streak are hard caps** (GitHub's own age;
   the 1-year contribution window), so every tier stays reachable.

It **writes a proposal, never source** - you review, then hand-apply the ceilings.

## Rate limits

Public data, your own token. Sequential requests only, a fixed delay between them, a
`User-Agent` header, and it honours `X-RateLimit-Remaining` / `Retry-After` - well under
the 5,000/hr REST and 5,000-point/hr GraphQL ceilings. It **resumes from a checkpoint**
(`sample.json`), so a network blip never costs the whole run. Ctrl-C saves progress.

## Run it

```bash
# Reads the GitHub token from $GITHUB_TOKEN, else dotnet user-secrets GitHub:Token.
python3 calibrate.py --target 500 --delay 1.5
```

Outputs `sample.json` (the raw pool) and `proposed-calibration.md` (per-metric
distribution + suggested `Cmax`). Both are gitignored - they're a working artifact, not
source of truth.

## Applying a new calibration

1. Edit the ceilings + bump `CalibrationVersion` in
   `src/Domain/Calibration/CalibrationTable.cs`, and update the pin in
   `tests/Domain.Tests/CalibrationTableTests.cs`.
2. Regenerate the golden fixtures:
   `UPDATE_GOLDEN=1 dotnet test --filter GoldenFixtureRegen`.
3. `dotnet test` - review the diff, and re-craft any scenario fixture (e.g. a tie-break)
   whose crafted outcome no longer holds under the new ceilings.
4. Both repos bump their app version in lockstep (a calibration change shifts scores).
