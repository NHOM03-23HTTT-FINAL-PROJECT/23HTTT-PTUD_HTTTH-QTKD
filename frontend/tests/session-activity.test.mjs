import assert from 'node:assert/strict';
import { test } from 'node:test';
import { createActivityReporter } from '../src/lib/auth/activity.ts';

test('continuous input renews a one-minute server session before its warning', async t => {
  t.mock.timers.enable({ apis: ['Date'], now: 1000 });
  let calls = 0;
  const started = Date.now();
  let deadline = started + 60_000;
  const activity = createActivityReporter(30 * 60_000, async () => {
    calls++;
    deadline = Date.now() + 60_000;
  }, () => ({ started, idle: deadline }));
  assert.equal(activity.idleWindowMs(), 60_000);
  for (let second = 0; second <= 60; second++) {
    await activity.report();
    assert.ok(deadline - Date.now() > activity.idleWindowMs() / 2);
    t.mock.timers.tick(1000);
  }
  assert.equal(calls, 4);
});

test('concurrent input shares a ping, while a new session gets its own schedule', async t => {
  t.mock.timers.enable({ apis: ['Date'], now: 1000 });
  const ping = t.mock.fn(async () => {});
  const session = () => createActivityReporter(30 * 60_000, ping, () => null);
  const first = session();
  const pending = first.report();
  assert.equal(first.report(), undefined);
  assert.equal(first.report(true), pending);
  await pending;
  t.mock.timers.tick(59_999);
  assert.equal(first.report(), undefined);
  await session().report();
  assert.equal(ping.mock.callCount(), 2);
  t.mock.timers.tick(1);
  await first.report();
  await first.report(true);
  assert.equal(ping.mock.callCount(), 4);
});

test('failed activity waits for input after a short backoff', async t => {
  t.mock.timers.enable({ apis: ['Date'], now: 1000 });
  const ping = t.mock.fn(async () => {});
  ping.mock.mockImplementationOnce(async () => { throw new Error('offline'); });
  const session = createActivityReporter(60_000, ping, () => null);
  await assert.rejects(session.report(), /offline/);
  t.mock.timers.tick(4999);
  assert.equal(session.report(), undefined);
  t.mock.timers.tick(1);
  assert.equal(ping.mock.callCount(), 1);
  await session.report();
  assert.equal(ping.mock.callCount(), 2);
});
