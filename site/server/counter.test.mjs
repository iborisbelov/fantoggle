import {test, before, after} from 'node:test';
import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {mkdtempSync, readFileSync, writeFileSync} from 'node:fs';
import {tmpdir} from 'node:os';
import {join} from 'node:path';

const dir = mkdtempSync(join(tmpdir(), 'counter-')), PORT = 4461, base = `http://127.0.0.1:${PORT}`;
const CHROME = 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) Chrome/140.0 Safari/537.36';
let child;
const start = async () => {
  child = spawn(process.execPath, [new URL('counter.mjs', import.meta.url).pathname.replace(/^\/(\w:)/, '$1')], {env: {...process.env, PORT, STATE_DIRECTORY: dir}, stdio: 'ignore'});
  for (let i = 0; i < 50; i++) { try { await fetch(base + '/api/downloads'); return; } catch { await new Promise(r => setTimeout(r, 50)); } }
};
const stop = () => new Promise(r => { child.once('exit', r); child.kill(); });
const get = (ip, more = {}, method = 'GET') => fetch(base + '/download', {method, headers: {'user-agent': CHROME, 'x-real-ip': ip, ...more}});
const count = async () => (await (await fetch(base + '/api/downloads')).json()).downloads;
before(start); after(stop);

test('counts people, not repeats, parts, checks or robots', async () => {
  assert.equal(await count(), 0);
  const r = await get('1.1.1.1');
  assert.equal(r.headers.get('x-accel-redirect'), '/_files/FanToggleSetup.exe');
  assert.match(r.headers.get('content-disposition'), /FanToggleSetup\.exe/);
  assert.equal(await count(), 1);
  await get('1.1.1.1'); assert.equal(await count(), 1, 'double click');
  await get('2.2.2.2', {range: 'bytes=5000-'}); assert.equal(await count(), 1, 'resumed part');
  await get('3.3.3.3', {}, 'HEAD'); assert.equal(await count(), 1, 'HEAD');
  await get('4.4.4.4', {'user-agent': 'Googlebot/2.1'}); assert.equal(await count(), 1, 'robot');
  await get('5.5.5.5'); assert.equal(await count(), 2, 'another person');
  assert.equal((await fetch(base + '/download', {method: 'POST'})).status, 405);
  assert.equal((await fetch(base + '/etc/passwd')).status, 404);
});

const look = async (ip, more = {}, method = 'POST') => (await fetch(base + '/api/views', {method, headers: {'user-agent': CHROME, 'x-real-ip': ip, ...more}})).json();

test('counts page views apart from downloads', async () => {
  assert.deepEqual(await look('1.1.1.1', {}, 'GET'), {views: 0}, 'reading the number does not change it');
  assert.deepEqual(await look('1.1.1.1'), {views: 1}, 'someone who has just downloaded still counts');
  assert.deepEqual(await look('1.1.1.1'), {views: 1}, 'reloaded at once');
  assert.deepEqual(await look('4.4.4.4', {'user-agent': 'Googlebot/2.1'}), {views: 1}, 'robot');
  assert.deepEqual(await look('5.5.5.5'), {views: 2}, 'another person');
  assert.equal((await fetch(base + '/api/downloads', {method: 'POST'})).status, 405);
  assert.equal((await fetch(base + '/api/views', {method: 'DELETE'})).status, 405);
  assert.equal(await count(), 2, 'downloads stay as they were');
});

test('the numbers survive a restart', async () => {
  await stop();
  assert.deepEqual(JSON.parse(readFileSync(join(dir, 'downloads.json'), 'utf8')), {downloads: 2});
  assert.deepEqual(JSON.parse(readFileSync(join(dir, 'views.json'), 'utf8')), {views: 2});
  await start(); assert.equal(await count(), 2); assert.deepEqual(await look('', {}, 'GET'), {views: 2});
});

test('a damaged file stops the service', async () => {
  await stop(); writeFileSync(join(dir, 'downloads.json'), '{"downloads":"x"}');
  const broken = spawn(process.execPath, child.spawnargs.slice(1), {env: {...process.env, PORT: 4462, STATE_DIRECTORY: dir}, stdio: 'ignore'});
  assert.notEqual(await new Promise(r => broken.once('exit', r)), 0);
  writeFileSync(join(dir, 'downloads.json'), '{"downloads":2}'); await start();
});
