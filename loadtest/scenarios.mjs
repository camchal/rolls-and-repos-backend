// Attack scenarios. Each isolates a different protective layer so the report tells
// a clean story. Every request sends X-Forwarded-Proto: https (so the app's
// production HTTPS-redirect no-ops, matching Cloud Run's edge). A rotating
// X-Forwarded-For simulates a botnet spraying from many IPs; omitting it makes all
// traffic share one source IP (so the per-IP limiter bites).

const CONNECTIONS = 50;
const DURATION = 15; // seconds per scenario

const rndOctet = () => 1 + Math.floor(Math.random() * 253);
const randomIp = () => `${rndOctet()}.${rndOctet()}.${rndOctet()}.${rndOctet()}`;
const randomUser = () => `bot-${Math.random().toString(36).slice(2, 12)}`;

// Build an autocannon `requests` entry whose path/headers are recomputed per request.
function dynamic({ pathFor, rotateIp }) {
  return [{
    method: 'GET',
    setupRequest(req) {
      req.path = pathFor();
      req.headers = {
        'x-forwarded-proto': 'https',
        ...(rotateIp ? { 'x-forwarded-for': randomIp() } : {}),
      };
      return req;
    },
  }];
}

export const scenarios = [
  {
    name: 'cache-absorption',
    title: 'A · Cache absorbs a flood on one popular user',
    description:
      'Many IPs all request the SAME username. Per-IP limiting is bypassed (distinct IPs), ' +
      'but the 30-min cache means only the FIRST request reaches GitHub — the rest are cache hits.',
    expect: 'Almost all 2xx · outbound to GitHub ≈ 1',
    opts: {
      connections: CONNECTIONS,
      duration: DURATION,
      requests: dynamic({ pathFor: () => '/api/character/octocat', rotateIp: true }),
    },
  },
  {
    name: 'per-ip-flood',
    title: 'B · Per-IP limiter stops a single-source flood',
    description:
      'One source IP hammers random usernames. The per-IP fixed window (30 / 10s) rejects ' +
      'the overflow with 429 before it ever reaches GitHub.',
    expect: 'Mostly 4xx (429) · outbound to GitHub small',
    opts: {
      connections: CONNECTIONS,
      duration: DURATION,
      requests: dynamic({ pathFor: () => `/api/character/${randomUser()}`, rotateIp: false }),
    },
  },
  {
    name: 'distributed-cache-bust',
    title: 'C · Budget guard caps a distributed cache-busting botnet',
    description:
      'The nasty one: many IPs (bypass per-IP) + a fresh random username every time (bypass cache). ' +
      'Every request is a cache miss, so only the outbound BUDGET stands between the bot and your ' +
      'GitHub token. Once the budget is spent the app returns 503 without calling GitHub.',
    expect: 'Some 2xx then 5xx (503) · outbound to GitHub CAPPED at the budget (500)',
    opts: {
      connections: CONNECTIONS,
      duration: DURATION,
      requests: dynamic({ pathFor: () => `/api/character/${randomUser()}`, rotateIp: true }),
    },
  },
  {
    name: 'resource-limit-fallback',
    title: 'D · Hyper-active accounts (DR-005 reduced-query fallback)',
    description:
      'Every username trips GitHub\'s RESOURCE_LIMITS_EXCEEDED, forcing the reduced-query fallback — ' +
      'which spends a SECOND budget slot. Shows the 2× outbound amplification is still budget-bounded.',
    expect: 'Mix of 2xx/5xx · outbound ≈ budget, with ~half being reduced fallback calls',
    opts: {
      connections: CONNECTIONS,
      duration: DURATION,
      requests: dynamic({
        pathFor: () => `/api/character/ratelimited-${Math.floor(Math.random() * 1e6)}`,
        rotateIp: true,
      }),
    },
  },
];
