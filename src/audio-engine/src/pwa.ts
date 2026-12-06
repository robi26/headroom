// The installed app (M4): updates waiting in the service worker, and the browser's install offer.
// Built as its own module (js/pwa.js). index.html registers the service worker and keeps an install
// offer that comes before .NET has started (window.headroomInstall).

interface InstallPrompt extends Event {
  prompt(): Promise<void>;
  userChoice: Promise<{ outcome: 'accepted' | 'dismissed' }>;
}

declare global {
  interface Window {
    headroomInstall?: InstallPrompt | null;
  }
}

/** What .NET is told; the methods are [JSInvokable] on the other side. */
interface Listener {
  invokeMethodAsync(method: 'OnUpdateReady' | 'OnInstallChanged', ...args: unknown[]): Promise<unknown>;
}

/** True when the app runs installed, in its own window. */
export function isInstalled(): boolean {
  return window.matchMedia('(display-mode: standalone)').matches;
}

/**
 * Tells .NET when a new version is installed and waiting, and when installing becomes possible or
 * is done. A new version waits until the user chooses to reload (applyUpdate): a reload ends a
 * session in progress, so the app never does it unasked.
 */
export async function watch(listener: Listener): Promise<void> {
  window.addEventListener('headroom:installable', () => void listener.invokeMethodAsync('OnInstallChanged', true));
  window.addEventListener('appinstalled', () => {
    window.headroomInstall = null;
    void listener.invokeMethodAsync('OnInstallChanged', false);
  });
  if (window.headroomInstall) void listener.invokeMethodAsync('OnInstallChanged', true);

  if (!('serviceWorker' in navigator)) return;
  const registration = await navigator.serviceWorker.getRegistration();
  if (!registration) return;
  const ready = () => void listener.invokeMethodAsync('OnUpdateReady');
  // Only an update replaces a running version; the very first install needs no reload.
  if (registration.waiting && navigator.serviceWorker.controller) ready();
  registration.addEventListener('updatefound', () => {
    const worker = registration.installing;
    worker?.addEventListener('statechange', () => {
      if (worker.state === 'installed' && navigator.serviceWorker.controller) ready();
    });
  });
  // Look for a new version now and whenever the app comes back to the front.
  void registration.update().catch(() => undefined);
  document.addEventListener('visibilitychange', () => {
    if (document.visibilityState === 'visible') void registration.update().catch(() => undefined);
  });
}

/** Lets the waiting version take over and reloads once it has. */
export async function applyUpdate(): Promise<void> {
  const registration = await navigator.serviceWorker?.getRegistration();
  if (!registration?.waiting) {
    location.reload();
    return;
  }
  navigator.serviceWorker.addEventListener('controllerchange', () => location.reload(), { once: true });
  registration.waiting.postMessage({ type: 'skip-waiting' });
}

/** Shows the browser's install dialog. Returns true when the user installed the app. */
export async function install(): Promise<boolean> {
  const offer = window.headroomInstall;
  if (!offer) return false;
  window.headroomInstall = null;
  await offer.prompt();
  return (await offer.userChoice).outcome === 'accepted';
}
