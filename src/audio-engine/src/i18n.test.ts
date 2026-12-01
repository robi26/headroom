import { afterEach, describe, expect, it, vi } from 'vitest';
import { t, TEXTS } from './i18n';

describe('widget texts', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('exist in every language with the same placeholders', () => {
    for (const key of Object.keys(TEXTS.en) as (keyof typeof TEXTS.en)[]) {
      const placeholders = (s: string) => (s.match(/\{\d+\}/g) ?? []).sort().join();
      expect(placeholders(TEXTS.de[key]), key).toBe(placeholders(TEXTS.en[key]));
      expect(TEXTS.de[key], key).not.toContain('ß');
    }
  });

  it('follow the document language and fall back to English', () => {
    expect(t('meter', '−20.0', '−12.0')).toBe('RMS −20.0 · peak −12.0 dBFS');

    vi.stubGlobal('document', { documentElement: { lang: 'de' } });
    expect(t('meter', '−20.0', '−12.0')).toBe('RMS −20.0 · Peak −12.0 dBFS');
    expect(t('band', 3)).toBe('Band 3');

    vi.stubGlobal('document', { documentElement: { lang: 'fr' } });
    expect(t('silent')).toBe('Silent');
  });
});
