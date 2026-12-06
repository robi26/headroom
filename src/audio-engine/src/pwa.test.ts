import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { applyUpdate, install, watch } from './pwa';

/** A minimal EventTarget-like stand-in that records listeners and can fire them. */
function target() {
  const listeners = new Map<string, Array<() => void>>();
  return {
    addEventListener: (type: string, fn: () => void) => listeners.set(type, [...(listeners.get(type) ?? []), fn]),
    fire: (type: string) => (listeners.get(type) ?? []).forEach((fn) => fn()),
  };
}

let win: ReturnType<typeof target> & { headroomInstall?: unknown; matchMedia: () => { matches: boolean } };
let doc: ReturnType<typeof target> & { visibilityState: string };
let container: ReturnType<typeof target> & { controller: unknown; getRegistration: () => Promise<unknown> };
let registration: ReturnType<typeof target> & { waiting: unknown; installing: unknown; update: () => Promise<void> };
let reload: ReturnType<typeof vi.fn>;
let calls: unknown[][];
const listener = { invokeMethodAsync: async (...args: unknown[]) => { calls.push(args); } };

beforeEach(() => {
  calls = [];
  reload = vi.fn();
  registration = { ...target(), waiting: null, installing: null, update: vi.fn(async () => undefined) };
  container = { ...target(), controller: {}, getRegistration: async () => registration };
  win = { ...target(), matchMedia: () => ({ matches: false }) };
  doc = { ...target(), visibilityState: 'visible' };
  vi.stubGlobal('window', win);
  vi.stubGlobal('document', doc);
  vi.stubGlobal('navigator', { serviceWorker: container });
  vi.stubGlobal('location', { reload });
});

afterEach(() => vi.unstubAllGlobals());

describe('watch', () => {
  it('reports a version that is already waiting to replace the running one', async () => {
    registration.waiting = {};
    await watch(listener);
    expect(calls).toEqual([['OnUpdateReady']]);
  });

  it('does not report the very first install, which replaces nothing', async () => {
    container.controller = null;
    registration.waiting = {};
    await watch(listener);
    expect(calls).toEqual([]);
  });

  it('reports a version found later once it is installed', async () => {
    await watch(listener);
    const worker = { ...target(), state: 'installing' };
    registration.installing = worker;
    registration.fire('updatefound');
    worker.state = 'installed';
    worker.fire('statechange');
    expect(calls).toEqual([['OnUpdateReady']]);
  });

  it('looks for updates when the app comes back to the front', async () => {
    await watch(listener);
    doc.fire('visibilitychange');
    expect(registration.update).toHaveBeenCalledTimes(2);
  });

  it('passes on an install offer that came before .NET started', async () => {
    win.headroomInstall = { prompt: async () => undefined, userChoice: Promise.resolve({ outcome: 'accepted' }) };
    await watch(listener);
    expect(calls).toContainEqual(['OnInstallChanged', true]);
  });
});

describe('install', () => {
  it('shows the offer once and says whether the user installed', async () => {
    const prompt = vi.fn(async () => undefined);
    win.headroomInstall = { prompt, userChoice: Promise.resolve({ outcome: 'accepted' }) };
    expect(await install()).toBe(true);
    expect(await install()).toBe(false);
    expect(prompt).toHaveBeenCalledTimes(1);
  });
});

describe('applyUpdate', () => {
  it('lets the waiting version take over, then reloads', async () => {
    const postMessage = vi.fn();
    registration.waiting = { postMessage };
    await applyUpdate();
    expect(postMessage).toHaveBeenCalledWith({ type: 'skip-waiting' });
    expect(reload).not.toHaveBeenCalled();
    container.fire('controllerchange');
    expect(reload).toHaveBeenCalledTimes(1);
  });
});
