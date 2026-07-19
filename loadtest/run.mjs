// Orchestrator: waits for the API, then for each scenario resets the mock's
// counters, runs autocannon, and records both the client-side result and the
// mock's outbound-call count. Writes results/summary.json for report.mjs.
//
//   node run.mjs            # run all scenarios
//   node run.mjs <name>     # run one (see scenarios.mjs)

import autocannon from 'autocannon';
import { writeFileSync, mkdirSync } from 'node:fs';
import { execSync } from 'node:child_process';
import { scenarios } from './scenarios.mjs';

const API = process.env.API_URL ?? 'http://localhost:8080';
const MOCK_ADMIN = process.env.MOCK_ADMIN ?? 'http://localhost:9099';

const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

async function waitForApi(timeoutMs = 90_000) {
  const deadline = Date.now() + timeoutMs;
  process.stdout.write('waiting for API /health …');
  while (Date.now() < deadline) {
    try {
      // Send X-Forwarded-Proto so the app's production HTTPS-redirect no-ops
      // (matches how the scenarios and Cloud Run's edge reach it).
      const res = await fetch(`${API}/health`, {
        headers: { 'x-forwarded-proto': 'https' },
        redirect: 'manual',
      });
      if (res.ok) { console.log(' up.'); return; }
    } catch { /* not ready yet */ }
    process.stdout.write('.');
    await sleep(1500);
  }
  throw new Error(`API not healthy at ${API} after ${timeoutMs}ms — is 'npm run up' done building?`);
}

const resetMock = () => fetch(`${MOCK_ADMIN}/__reset`, { method: 'POST' }).then((r) => r.json());
const mockStats = () => fetch(`${MOCK_ADMIN}/__stats`).then((r) => r.json());

// Restart the app between scenarios so each starts with a clean, isolated
// in-memory state: the process-wide budget window and the cache both reset.
// Without this, all scenarios share one 500-call budget window and starve later ones.
async function restartApi() {
  process.stdout.write('  restarting api for a clean budget/cache …');
  execSync('docker compose restart api', { stdio: 'ignore' });
  await waitForApi();
}

function runScenario(scn) {
  return new Promise((resolve, reject) => {
    const instance = autocannon({ url: API, ...scn.opts }, (err, result) =>
      err ? reject(err) : resolve(result));
    autocannon.track(instance, { renderProgressBar: true, renderResultsTable: false });
  });
}

function summarize(scn, result, mock) {
  const n = (k) => Number(result[k] ?? 0);
  const c2xx = n('2xx');
  const c4xx = n('4xx');
  const c5xx = n('5xx');
  const responses = n('1xx') + c2xx + n('3xx') + c4xx + c5xx;
  return {
    name: scn.name,
    title: scn.title,
    description: scn.description,
    expect: scn.expect,
    durationSec: result.duration,
    sent: result.requests?.sent ?? responses,
    responses,
    served2xx: c2xx,
    rateLimited4xx: c4xx,
    degraded5xx: c5xx,
    errors: n('errors') + n('timeouts'),
    reqPerSec: Math.round(result.requests?.average ?? 0),
    latency: {
      p50: result.latency?.p50 ?? 0,
      p90: result.latency?.p90 ?? 0,
      p99: result.latency?.p99 ?? 0,
      max: result.latency?.max ?? 0,
    },
    outboundToGitHub: mock.outboundTotal,
    outboundBreakdown: {
      full: mock.full, reduced: mock.reduced, resourceLimited: mock.resourceLimited,
      notFound: mock.notFound, org: mock.org,
    },
    protectionRatio: Math.round(responses / Math.max(1, mock.outboundTotal)),
  };
}

async function main() {
  const which = process.argv[2] ?? 'all';
  const selected = which === 'all' ? scenarios : scenarios.filter((s) => s.name === which);
  if (selected.length === 0) {
    console.error(`unknown scenario '${which}'. Options: ${scenarios.map((s) => s.name).join(', ')}, all`);
    process.exit(1);
  }

  await waitForApi();
  mkdirSync('results', { recursive: true });

  const summary = [];
  for (const scn of selected) {
    console.log(`\n▶ ${scn.title}`);
    console.log(`  ${scn.description}`);
    console.log(`  expect: ${scn.expect}\n`);
    await restartApi();
    await resetMock();
    const result = await runScenario(scn);
    const stats = await mockStats();
    const row = summarize(scn, result, stats);
    summary.push(row);
    writeFileSync(`results/${scn.name}.json`, JSON.stringify({ result, stats, row }, null, 2));
    console.log(
      `  → ${row.responses.toLocaleString()} responses | ` +
      `2xx ${row.served2xx.toLocaleString()} · 4xx ${row.rateLimited4xx.toLocaleString()} · 5xx ${row.degraded5xx.toLocaleString()} | ` +
      `outbound to GitHub: ${row.outboundToGitHub.toLocaleString()} ` +
      `(${row.protectionRatio}:1 protection)`,
    );
  }

  writeFileSync('results/summary.json', JSON.stringify(summary, null, 2));
  console.log(`\n✓ wrote results/summary.json — run 'npm run report' to render report.html`);
}

main().catch((e) => { console.error(e); process.exit(1); });
