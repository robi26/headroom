/**
 * Calls `fn` at most once per `intervalMs` with the latest arguments (leading and trailing).
 * `flush()` runs a pending call immediately, `cancel()` drops it.
 */
export function throttle<Args extends unknown[]>(fn: (...args: Args) => void, intervalMs: number) {
  let last = -Infinity;
  let timer: ReturnType<typeof setTimeout> | null = null;
  let pending: Args | null = null;

  const run = () => {
    timer = null;
    if (!pending) return;
    const args = pending;
    pending = null;
    last = Date.now();
    fn(...args);
  };

  return {
    call(...args: Args): void {
      pending = args;
      const wait = intervalMs - (Date.now() - last);
      if (wait <= 0) {
        if (timer) clearTimeout(timer);
        run();
      } else if (!timer) {
        timer = setTimeout(run, wait);
      }
    },
    flush(): void {
      if (timer) clearTimeout(timer);
      run();
    },
    cancel(): void {
      if (timer) clearTimeout(timer);
      timer = null;
      pending = null;
    },
  };
}
