// Renders results/summary.json into a self-contained report.html with charts.
// Open it in any browser (needs internet for the Chart.js CDN).

import { readFileSync, writeFileSync } from 'node:fs';

let summary;
try {
  summary = JSON.parse(readFileSync('results/summary.json', 'utf8'));
} catch {
  console.error("no results/summary.json — run 'npm run bench' first.");
  process.exit(1);
}

const labels = summary.map((s) => s.title.split(' · ')[0]); // "A", "B", ...
const html = `<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8" />
<meta name="viewport" content="width=device-width, initial-scale=1" />
<title>Rolls &amp; Repos — Bot-Attack Load Test</title>
<script src="https://cdn.jsdelivr.net/npm/chart.js@4"></script>
<style>
  :root { color-scheme: dark; }
  body { font-family: -apple-system, system-ui, sans-serif; background:#0d1117; color:#e6edf3; margin:0; padding:2rem; }
  h1 { margin:0 0 .25rem; }
  .sub { color:#8b949e; margin-bottom:2rem; }
  .grid { display:grid; grid-template-columns:1fr 1fr; gap:1.5rem; }
  .card { background:#161b22; border:1px solid #30363d; border-radius:12px; padding:1.25rem; }
  .card.full { grid-column:1 / -1; }
  h2 { font-size:1rem; margin:0 0 1rem; color:#e6edf3; }
  canvas { max-height:340px; }
  table { width:100%; border-collapse:collapse; font-size:.85rem; }
  th, td { text-align:right; padding:.5rem .6rem; border-bottom:1px solid #21262d; }
  th:first-child, td:first-child { text-align:left; }
  thead th { color:#8b949e; font-weight:600; }
  .ratio { color:#3fb950; font-weight:700; }
  .scn { margin-top:2rem; }
  .scn h3 { margin:0 0 .25rem; }
  .scn p { color:#8b949e; margin:.15rem 0; }
  .tag { display:inline-block; background:#1f6feb22; color:#58a6ff; border:1px solid #1f6feb55; padding:.1rem .5rem; border-radius:6px; font-size:.75rem; }
  .foot { color:#6e7681; font-size:.8rem; margin-top:2rem; }
</style>
</head>
<body>
  <h1>🎲 Rolls &amp; Repos — Bot-Attack Simulation</h1>
  <div class="sub">The headline: no matter how many requests hit the API, outbound calls to GitHub stay capped. <b>Zero traffic reached real GitHub</b> — a local mock counted every call.</div>

  <div class="grid">
    <div class="card full">
      <h2>Inbound responses vs. outbound calls to GitHub &nbsp;<span class="tag">log scale — smaller GitHub bar is better</span></h2>
      <canvas id="headline"></canvas>
    </div>
    <div class="card">
      <h2>Response outcomes (served / rate-limited / degraded)</h2>
      <canvas id="outcomes"></canvas>
    </div>
    <div class="card">
      <h2>Latency (ms)</h2>
      <canvas id="latency"></canvas>
    </div>
    <div class="card full">
      <h2>Summary</h2>
      <table>
        <thead><tr>
          <th>Scenario</th><th>Responses</th><th>2xx</th><th>4xx</th><th>5xx</th>
          <th>req/s</th><th>p99 ms</th><th>→ GitHub</th><th>Protection</th>
        </tr></thead>
        <tbody>
          ${summary.map((s) => `<tr>
            <td>${s.title}</td>
            <td>${s.responses.toLocaleString()}</td>
            <td>${s.served2xx.toLocaleString()}</td>
            <td>${s.rateLimited4xx.toLocaleString()}</td>
            <td>${s.degraded5xx.toLocaleString()}</td>
            <td>${s.reqPerSec.toLocaleString()}</td>
            <td>${Math.round(s.latency.p99)}</td>
            <td>${s.outboundToGitHub.toLocaleString()}</td>
            <td class="ratio">${s.protectionRatio}:1</td>
          </tr>`).join('')}
        </tbody>
      </table>
    </div>
  </div>

  ${summary.map((s) => `<div class="scn">
    <h3>${s.title}</h3>
    <p>${s.description}</p>
    <p><span class="tag">expected: ${s.expect}</span></p>
    <p>Fired <b>${s.responses.toLocaleString()}</b> requests → <b>${s.outboundToGitHub.toLocaleString()}</b> reached GitHub
       (full ${s.outboundBreakdown.full}, reduced ${s.outboundBreakdown.reduced}, resource-limited ${s.outboundBreakdown.resourceLimited}).</p>
  </div>`).join('')}

  <div class="foot">Generated ${new Date().toISOString()} · local mock, no real GitHub traffic.</div>

<script>
const DATA = ${JSON.stringify(summary)};
const L = ${JSON.stringify(labels)};
const grid = { color:'#21262d' }, ticks = { color:'#8b949e' };
const base = { plugins:{ legend:{ labels:{ color:'#e6edf3' } } }, scales:{ x:{ grid, ticks }, y:{ grid, ticks } } };

new Chart(headline, { type:'bar', data:{ labels:L, datasets:[
  { label:'Inbound responses', data:DATA.map(s=>s.responses), backgroundColor:'#1f6feb' },
  { label:'Outbound to GitHub', data:DATA.map(s=>s.outboundToGitHub), backgroundColor:'#3fb950' },
]}, options:{ ...base, scales:{ x:{ grid, ticks }, y:{ type:'logarithmic', grid, ticks } } } });

new Chart(outcomes, { type:'bar', data:{ labels:L, datasets:[
  { label:'2xx served', data:DATA.map(s=>s.served2xx), backgroundColor:'#3fb950' },
  { label:'4xx rate-limited', data:DATA.map(s=>s.rateLimited4xx), backgroundColor:'#d29922' },
  { label:'5xx degraded', data:DATA.map(s=>s.degraded5xx), backgroundColor:'#f85149' },
]}, options:{ ...base, scales:{ x:{ stacked:true, grid, ticks }, y:{ stacked:true, grid, ticks } } } });

new Chart(latency, { type:'bar', data:{ labels:L, datasets:[
  { label:'p50', data:DATA.map(s=>s.latency.p50), backgroundColor:'#58a6ff' },
  { label:'p90', data:DATA.map(s=>s.latency.p90), backgroundColor:'#bc8cff' },
  { label:'p99', data:DATA.map(s=>s.latency.p99), backgroundColor:'#f778ba' },
]}, options:base });
</script>
</body>
</html>`;

writeFileSync('report.html', html);
console.log('✓ wrote report.html — open it in a browser.');
