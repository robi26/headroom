// Texts the widgets write themselves (aria labels, the meter readout), in the page's language
// (<html lang>, set by .NET at startup; ADR-0014). Everything else is translated in .NET.

const EN = {
  plotEditable: 'Spectrum and EQ curve. Use the band buttons to adjust the EQ.',
  plot: 'Spectrum',
  eqBand: 'EQ band',
  band: 'Band {0}',
  silent: 'Silent',
  meter: 'RMS {0} · peak {1} dBFS',
  peaking: 'Bell',
  lowshelf: 'Low shelf',
  highshelf: 'High shelf',
  highpass: 'High-pass 12 dB/oct',
  highpass24: 'High-pass 24 dB/oct',
};

export type TextKey = keyof typeof EN;

/** German: "du", Swiss orthography, console jargon kept (Bell, Shelf, High-Pass, Peak). */
const DE: Record<TextKey, string> = {
  plotEditable: 'Spektrum und EQ-Kurve. Mit den Band-Knöpfen stellst du den EQ ein.',
  plot: 'Spektrum',
  eqBand: 'EQ-Band',
  band: 'Band {0}',
  silent: 'Stumm',
  meter: 'RMS {0} · Peak {1} dBFS',
  peaking: 'Bell',
  lowshelf: 'Low Shelf',
  highshelf: 'High Shelf',
  highpass: 'High-Pass 12 dB/Okt.',
  highpass24: 'High-Pass 24 dB/Okt.',
};

export const TEXTS: Record<'en' | 'de', Record<TextKey, string>> = { en: EN, de: DE };

/** The page language: "de" for any German variant, otherwise "en". */
export function pageLanguage(): 'en' | 'de' {
  const lang = typeof document === 'undefined' ? '' : document.documentElement.lang;
  return lang.toLowerCase().startsWith('de') ? 'de' : 'en';
}

/** The text for key in the page language; {0}, {1} … are replaced by args. */
export function t(key: TextKey, ...args: (string | number)[]): string {
  return TEXTS[pageLanguage()][key].replace(/\{(\d+)\}/g, (_, i: string) => String(args[Number(i)] ?? ''));
}
