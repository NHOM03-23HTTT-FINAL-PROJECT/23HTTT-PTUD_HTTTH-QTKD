import assert from 'node:assert/strict';
import { test } from 'node:test';
import { acceptAuth, apiRequest, clearApiAuth, loginHttp } from '../src/lib/http/client.ts';

const auth = { accessToken: 'token', user: { id: 'u', roles: ['NV_KD'], permissions: [] } };
const json = body => new Response(JSON.stringify(body), { status: 200 });

// Each call to fetch stays pending until the test answers it.
async function server(t) {
  const calls = [];
  const original = globalThis.fetch;
  globalThis.fetch = (url, init) => new Promise((resolve, reject) => {
    if (url.endsWith('/auth/login')) return resolve(json(auth));
    calls.push({ url, init, resolve: body => resolve(json(body)) });
    init.signal.addEventListener('abort', () => reject(init.signal.reason));
  });
  t.after(() => { globalThis.fetch = original; clearApiAuth(); });
  await loginHttp({});
  acceptAuth(auth);
  return calls;
}
const tick = () => new Promise(resolve => setTimeout(resolve, 5));

test('identical reads in flight share one request and do not share the object', async t => {
  const calls = await server(t);
  const first = apiRequest('/customers'), second = apiRequest('/customers', { method: 'GET' });
  await tick();
  assert.equal(calls.length, 1);
  calls[0].resolve({ items: [1] });
  const [a, b] = await Promise.all([first, second]);
  assert.deepEqual(a, b);
  assert.notEqual(a, b);
});

test('GET options are preserved without joining or invalidating a plain read', async t => {
  const calls = await server(t);
  const plain = apiRequest('/customers');
  const custom = ['a', 'b'].map(key => apiRequest('/customers', {
    method: 'GET', headers: { 'Idempotency-Key': key }, cache: 'no-store', credentials: 'omit',
  }));
  const again = apiRequest('/customers');
  await tick();
  assert.equal(calls.length, 3);
  calls[0].resolve('plain');
  for (const call of calls.slice(1)) {
    assert.equal(call.init.cache, 'no-store');
    assert.equal(call.init.credentials, 'omit');
    call.resolve(call.init.headers.get('Idempotency-Key'));
  }
  assert.deepEqual(await Promise.all([plain, ...custom, again]), ['plain', 'a', 'b', 'plain']);
});

test('an effect that aborts and immediately reads again keeps the request already sent', async t => {
  const calls = await server(t);
  const mount = new AbortController();
  const first = apiRequest('/contracts', { signal: mount.signal });
  await tick();
  mount.abort();
  const second = apiRequest('/contracts', { signal: new AbortController().signal });
  await assert.rejects(first, { name: 'AbortError' });
  await tick();
  assert.equal(calls.length, 1);
  assert.equal(calls[0].init.signal.aborted, false);
  calls[0].resolve({ ok: true });
  assert.deepEqual(await second, { ok: true });
});

test('a request nobody waits for is cancelled', async t => {
  const calls = await server(t);
  const only = new AbortController();
  const read = apiRequest('/areas', { signal: only.signal });
  await tick();
  only.abort();
  await assert.rejects(read, { name: 'AbortError' });
  await tick();
  assert.equal(calls[0].init.signal.aborted, true);
});

test('a read issued after a write never joins a read started before it', async t => {
  const calls = await server(t);
  const before = apiRequest('/price-lists');
  await tick();
  const write = apiRequest('/price-lists/BG-1/cancel', { method: 'POST', body: '{}' });
  await tick();
  const after = apiRequest('/price-lists');
  await tick();
  assert.equal(calls.length, 3);
  calls[0].resolve({ version: 1 });
  calls[1].resolve({});
  calls[2].resolve({ version: 2 });
  assert.deepEqual(await Promise.all([before, write, after]), [{ version: 1 }, {}, { version: 2 }]);
});
