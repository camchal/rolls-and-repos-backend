// Mock GitHub GraphQL API for load testing. Zero dependencies (Node built-ins).
//
//  • TLS server on :443 answering as api.github.com — returns canned responses
//    shaped exactly like the real GraphQL payload the app's mapper deserializes.
//  • Every request increments a counter → this is "how many calls reached GitHub".
//  • Admin HTTP server on :9099 exposes /__stats and /__reset for the harness.
//
// Username prefixes drive behaviour so scenarios can target each code path:
//   ratelimited-*  → primary query returns RESOURCE_LIMITS_EXCEEDED (triggers the
//                    DR-005 reduced-query fallback); the reduced query then succeeds.
//   notfound-*     → owner null (→ 404 NotFound)
//   org-*          → Organization typename (→ 404 NotAPerson)
//   anything else  → a valid User profile (→ 200)

import https from 'node:https';
import http from 'node:http';
import { readFileSync } from 'node:fs';

const LATENCY = Number(process.env.MOCK_LATENCY_MS ?? '40');
const TLS_PORT = Number(process.env.TLS_PORT ?? '443');
const ADMIN_PORT = Number(process.env.ADMIN_PORT ?? '9099');

const blank = () => ({
  outboundTotal: 0, // every call that reached "GitHub"
  full: 0,          // successful primary User queries
  reduced: 0,       // DR-005 reduced fallback queries
  resourceLimited: 0, // primary queries rejected with RESOURCE_LIMITS_EXCEEDED
  notFound: 0,
  org: 0,
  startedAt: new Date().toISOString(),
});
let stats = blank();

function userPayload(login) {
  const seed = [...login].reduce((a, c) => a + c.charCodeAt(0), 0);
  const id = 1_000_000 + (seed % 9_000_000);
  const weeks = [];
  for (let w = 0; w < 6; w++) {
    const days = [];
    for (let d = 0; d < 7; d++) {
      days.push({ date: `2025-0${1 + (w % 9)}-0${1 + d}`, contributionCount: (seed + w * 7 + d) % 4 });
    }
    weeks.push({ contributionDays: days });
  }
  return {
    data: {
      repositoryOwner: {
        __typename: 'User',
        login,
        databaseId: id,
        avatarUrl: `https://avatars.githubusercontent.com/u/${id}`,
        bio: 'load-test synthetic profile',
        createdAt: '2016-04-12T10:00:00Z',
        followers: { totalCount: (seed * 13) % 5000 },
        contributionsCollection: {
          totalPullRequestContributions: (seed * 3) % 400,
          totalPullRequestReviewContributions: (seed * 5) % 300,
          totalIssueContributions: (seed * 7) % 200,
          contributionCalendar: { totalContributions: (seed * 11) % 3000, weeks },
        },
        repositories: {
          nodes: Array.from({ length: 20 }, (_, i) => ({
            stargazerCount: Math.max(0, 9000 - (seed % 5000) - i * 50),
            primaryLanguage: { name: ['C#', 'TypeScript', 'Go', 'Rust', 'Python'][(seed + i) % 5] },
          })),
        },
      },
    },
  };
}

const RESOURCE_LIMITED = {
  data: { repositoryOwner: null },
  errors: [{ type: 'RESOURCE_LIMITS_EXCEEDED', message: 'The query exceeded a resource limit.' }],
};
const NOT_FOUND = { data: { repositoryOwner: null } };
const orgPayload = (login) => ({
  data: { repositoryOwner: { __typename: 'Organization', login, databaseId: 42, avatarUrl: 'https://avatars.githubusercontent.com/u/42' } },
});

const tls = https.createServer(
  { key: readFileSync('/certs/server.key'), cert: readFileSync('/certs/server.crt') },
  (req, res) => {
    let body = '';
    req.on('data', (c) => (body += c));
    req.on('end', () => {
      let login = '';
      let query = '';
      try {
        const j = JSON.parse(body || '{}');
        login = (j.variables?.login ?? '').toString();
        query = (j.query ?? '').toString();
      } catch { /* malformed — still count it */ }

      const reduced = query.includes('ProfileByLoginReduced');
      stats.outboundTotal++;

      const l = login.toLowerCase();
      let payload;
      if (l.startsWith('ratelimited')) {
        if (reduced) { stats.reduced++; payload = userPayload(login); }
        else { stats.resourceLimited++; payload = RESOURCE_LIMITED; }
      } else if (l.startsWith('notfound')) {
        stats.notFound++; payload = NOT_FOUND;
      } else if (l.startsWith('org')) {
        stats.org++; payload = orgPayload(login);
      } else {
        if (reduced) stats.reduced++; else stats.full++;
        payload = userPayload(login);
      }

      const send = () => {
        res.writeHead(200, { 'content-type': 'application/json' });
        res.end(JSON.stringify(payload));
      };
      LATENCY > 0 ? setTimeout(send, LATENCY) : send();
    });
  },
);
tls.listen(TLS_PORT, () => console.log(`mock github (TLS) listening on :${TLS_PORT} as api.github.com`));

const admin = http.createServer((req, res) => {
  if (req.url === '/__stats') {
    res.writeHead(200, { 'content-type': 'application/json' });
    res.end(JSON.stringify(stats));
  } else if (req.url === '/__reset' && req.method === 'POST') {
    stats = blank();
    res.writeHead(200, { 'content-type': 'application/json' });
    res.end('{"ok":true}');
  } else if (req.url === '/__health') {
    res.writeHead(200);
    res.end('ok');
  } else {
    res.writeHead(404);
    res.end();
  }
});
admin.listen(ADMIN_PORT, () => console.log(`mock admin listening on :${ADMIN_PORT}`));
