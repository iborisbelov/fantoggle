// Hands out FanToggleSetup.exe and counts how often. Keeps one number and nothing about the visitors.
import {createServer} from 'node:http';
import {readFileSync, renameSync, writeFileSync, existsSync} from 'node:fs';
import {join} from 'node:path';

const PORT = Number(process.env.PORT ?? 4460);
const STORE = join(process.env.STATE_DIRECTORY ?? '.', 'downloads.json');
const BOTS = /bot|crawl|spider|slurp|preview|facebookexternalhit|monitor|curl|wget|python|headless/i;
const AGAIN = 10_000; // a second click, or a browser fetching the file in parts, is the same download

// A damaged file must stop the service rather than silently start again from zero.
let count = existsSync(STORE) ? JSON.parse(readFileSync(STORE, 'utf8')).downloads : 0;
if (!Number.isSafeInteger(count) || count < 0) throw new Error(`Unreadable counter in ${STORE}`);
const recent = new Map();

function add() {
  count++;
  writeFileSync(STORE + '.new', JSON.stringify({downloads: count}));
  renameSync(STORE + '.new', STORE);
}

function isNew(request) {
  if (request.method !== 'GET' || BOTS.test(request.headers['user-agent'] ?? 'bot')) return false;
  if (!/^bytes=0-/.test(request.headers.range ?? 'bytes=0-')) return false;
  const visitor = request.headers['x-real-ip'] ?? '', now = Date.now();
  for (const [who, when] of recent) if (now - when > AGAIN) recent.delete(who); else break; // oldest first
  if (recent.has(visitor)) return false;
  recent.set(visitor, now);
  return true;
}

createServer((request, response) => {
  const path = request.url.split('?')[0];
  if (!['GET', 'HEAD'].includes(request.method)) return response.writeHead(405, {Allow: 'GET, HEAD'}).end();
  if (path === '/download') {
    if (isNew(request)) add();
    return response.writeHead(200, {
      'X-Accel-Redirect': '/_files/FanToggleSetup.exe', // nginx sends the file itself
      'Content-Type': 'application/vnd.microsoft.portable-executable',
      'Content-Disposition': 'attachment; filename="FanToggleSetup.exe"',
      'Cache-Control': 'no-store',
    }).end();
  }
  if (path === '/api/downloads') return response.writeHead(200, {'Content-Type': 'application/json', 'Cache-Control': 'no-store'}).end(JSON.stringify({downloads: count}));
  response.writeHead(404).end();
}).listen(PORT, '127.0.0.1');
