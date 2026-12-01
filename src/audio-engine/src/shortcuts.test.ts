import { describe, expect, it } from 'vitest';
import { shortcutKey, type KeyInput } from './shortcuts';

const KEYS = new Set(['Space', 'Enter', 's', '1', 'ArrowUp']);

/** A stand-in element: matches the selectors it is given. */
function element(...matches: string[]): EventTarget {
  return { closest: (selector: string) => (matches.some((m) => selector.includes(m)) ? {} : null) } as unknown as EventTarget;
}

const press = (key: string, target: EventTarget | null = null, extra: Partial<KeyInput> = {}): string | null =>
  shortcutKey({ key, altKey: false, ctrlKey: false, metaKey: false, repeat: false, target, ...extra }, KEYS);

describe('shortcutKey', () => {
  it('names the keys the page asked for', () => {
    expect(press(' ')).toBe('Space');
    expect(press('S')).toBe('s');
    expect(press('1')).toBe('1');
    expect(press('ArrowUp')).toBe('ArrowUp');
    expect(press('x')).toBeNull();
  });

  it('leaves modified and repeated keys alone', () => {
    expect(press('s', null, { ctrlKey: true })).toBeNull();
    expect(press('s', null, { metaKey: true })).toBeNull();
    expect(press('1', null, { altKey: true })).toBeNull();
    expect(press('ArrowUp', null, { repeat: true })).toBeNull();
  });

  it('leaves typing in form fields and sliders alone', () => {
    expect(press('1', element('input'))).toBeNull();
    expect(press('ArrowUp', element('[role="slider"]'))).toBeNull();
  });

  it('lets Space and Enter press a focused button, but still takes other keys there', () => {
    expect(press(' ', element('button'))).toBeNull();
    expect(press('Enter', element('a[href]'))).toBeNull();
    expect(press('s', element('button'))).toBe('s');
    expect(press('Enter', element('div'))).toBe('Enter');
  });
});
