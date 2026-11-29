import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { throttle } from './throttle';

describe('throttle', () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it('calls at once, then at most once per interval with the latest arguments', () => {
    const calls: number[] = [];
    const t = throttle((n: number) => calls.push(n), 50);
    t.call(1);
    t.call(2);
    t.call(3);
    expect(calls).toEqual([1]);
    vi.advanceTimersByTime(50);
    expect(calls).toEqual([1, 3]);
  });

  it('flush sends the pending call immediately', () => {
    const calls: number[] = [];
    const t = throttle((n: number) => calls.push(n), 50);
    t.call(1);
    t.call(2);
    t.flush();
    expect(calls).toEqual([1, 2]);
    vi.advanceTimersByTime(100);
    expect(calls).toEqual([1, 2]);
  });

  it('cancel drops the pending call', () => {
    const calls: number[] = [];
    const t = throttle((n: number) => calls.push(n), 50);
    t.call(1);
    t.call(2);
    t.cancel();
    vi.advanceTimersByTime(100);
    expect(calls).toEqual([1]);
  });
});
