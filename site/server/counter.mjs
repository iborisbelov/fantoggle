// Hands out FanToggleSetup.exe and counts how often, and counts how often the page is opened.
// Keeps two numbers and nothing about the visitors.
import {createServer} from 'node:http';
import {readFileSync, renameSync, writeFileSync, existsSync} from 'node:fs';
import {join} from 'node:path';

const PORT = Number(process.env.PORT ?? 4460);
const BOTS = /bot|crawl|spider|slurp|preview|facebookexternalhit|monitor|curl|wget|python|headless/i;
const AGAIN = 10_000; // a second click, a reload, or a browser fetching the file in parts, is the same visit

/** One number in its own file. */
function counter(name) {
  const store = join(process.env.STATE_DIRECTORY ?? '.', `${name}.json`), recent = new Map();
  // A damaged file must stop the service rather than silently start again from zero.
  let count = existsSync(store) ? JSON.parse(readFileSync(store, 'utf8'))[name] : 0;
  if (!Number.isSafeInteger(count) || count < 0) throw new Error(`Unreadable counter in ${store}`);
  return {
    json: () => JSON.stringify({[name]: count}),
    add(request) {
      if (BOTS.test(request.headers['user-agent'] ?? 'bot')) return;
      const visitor = request.headers['x-real-ip'] ?? '', now = Date.now();
      for (const [who, when] of recent) if (now - when > AGAIN) recent.delete(who); else break; // oldest first
      if (recent.has(visitor)) return;
      recent.set(visitor, now);
      count++;
      writeFileSync(store + '.new', this.json());
      renameSync(store + '.new', store);
    },
  };
}
const downloads = counter('downloads'), views = counter('views');

const PATHS = {
  '/download': ['GET', 'HEAD'],
  '/api/downloads': ['GET', 'HEAD'],
  '/api/views': ['GET', 'HEAD', 'POST'], // POST counts one more
};

createServer((request, response) => {
  const path = request.url.split('?')[0], allowed = Object.hasOwn(PATHS, path) && PATHS[path];
  if (!allowed) return response.writeHead(404).end();
  if (!allowed.includes(request.method)) return response.writeHead(405, {Allow: allowed.join(', ')}).end();
  if (path === '/download') {
    if (request.method === 'GET' && /^bytes=0-/.test(request.headers.range ?? 'bytes=0-')) downloads.add(request);
    return response.writeHead(200, {
      'X-Accel-Redirect': '/_files/FanToggleSetup.exe', // nginx sends the file itself
      'Content-Type': 'application/vnd.microsoft.portable-executable',
      'Content-Disposition': 'attachment; filename="FanToggleSetup.exe"',
      'Cache-Control': 'no-store',
    }).end();
  }
  if (request.method === 'POST') views.add(request);
  response.writeHead(200, {'Content-Type': 'application/json', 'Cache-Control': 'no-store'}).end((path === '/api/views' ? views : downloads).json());
}).listen(PORT, '127.0.0.1');
