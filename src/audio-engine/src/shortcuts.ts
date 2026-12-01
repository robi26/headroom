// Page-wide keyboard shortcuts for exercises (Space play, S switch A/B, 1-0 bands, ...).
// Built as its own module (js/shortcuts.js), used by the KeyboardShortcuts Blazor component.

/** The .NET side: a DotNetObjectReference with an OnShortcut(key) method. */
export interface ShortcutListener {
  invokeMethodAsync(method: string, ...args: unknown[]): Promise<unknown>;
}

/** The parts of a KeyboardEvent the filter looks at. */
export interface KeyInput {
  key: string;
  altKey: boolean;
  ctrlKey: boolean;
  metaKey: boolean;
  repeat: boolean;
  target: EventTarget | null;
}

/** Elements that use these keys themselves: typing, choosing, sliders. */
const EDITABLE = 'input, textarea, select, [contenteditable=""], [contenteditable="true"], [role="slider"]';
/** Elements where Space and Enter already mean "press this". */
const PRESSABLE = 'button, a[href], summary, [role="button"]';

/**
 * The shortcut name for a key event, or null when the page should not handle it: a modifier is
 * held, the key repeats, focus is in a form field, or Space/Enter would press a focused button.
 * Letters are lower-cased; Space is "Space".
 */
export function shortcutKey(e: KeyInput, keys: ReadonlySet<string>): string | null {
  if (e.altKey || e.ctrlKey || e.metaKey || e.repeat) return null;
  const target = isElement(e.target) ? e.target : null;
  if (target?.closest(EDITABLE)) return null;
  const key = e.key === ' ' ? 'Space' : e.key.length === 1 ? e.key.toLowerCase() : e.key;
  if ((key === 'Space' || key === 'Enter') && target?.closest(PRESSABLE)) return null;
  return keys.has(key) ? key : null;
}

/** Listens on the document until disposed. */
export function listen(listener: ShortcutListener, keys: string[]): { dispose(): void } {
  const wanted = new Set(keys);
  const onKeyDown = (e: KeyboardEvent) => {
    const key = shortcutKey(e, wanted);
    if (!key) return;
    e.preventDefault();
    // The component may already be gone; a rejected call is not an error here.
    listener.invokeMethodAsync('OnShortcut', key).catch(() => {});
  };
  document.addEventListener('keydown', onKeyDown);
  return { dispose: () => document.removeEventListener('keydown', onKeyDown) };
}

function isElement(target: EventTarget | null): target is Element {
  return !!target && typeof (target as Partial<Element>).closest === 'function';
}
