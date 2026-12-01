import type { FilterKind, ProcessorSpec } from './types';

// Shared scales and limits. The C# side has the same limits in Headroom.Core.Eq.EqLimits.

export const FREQ_MIN = 20;
export const FREQ_MAX = 20000;
export const GAIN_MAX_DB = 18;
export const Q_MIN = 0.3;
export const Q_MAX = 12;

/** ISO octave centres, drawn as grid lines and labels. */
export const ISO_CENTRES: readonly { hz: number; label: string }[] = [
  { hz: 31.5, label: '31.5' },
  { hz: 63, label: '63' },
  { hz: 125, label: '125' },
  { hz: 250, label: '250' },
  { hz: 500, label: '500' },
  { hz: 1000, label: '1k' },
  { hz: 2000, label: '2k' },
  { hz: 4000, label: '4k' },
  { hz: 8000, label: '8k' },
  { hz: 16000, label: '16k' },
];

const LOG_MIN = Math.log10(FREQ_MIN);
const LOG_SPAN = Math.log10(FREQ_MAX) - LOG_MIN;

/** Frequency to position 0..1 on a log axis from 20 Hz to 20 kHz. */
export function freqToUnit(hz: number): number {
  return (Math.log10(hz) - LOG_MIN) / LOG_SPAN;
}

/** Position 0..1 on the log axis to frequency. */
export function unitToFreq(unit: number): number {
  return Math.pow(10, LOG_MIN + unit * LOG_SPAN);
}

export const clamp = (value: number, min: number, max: number): number => Math.min(max, Math.max(min, value));

export function clampBand(band: ProcessorSpec): ProcessorSpec {
  return {
    kind: band.kind,
    frequencyHz: clamp(band.frequencyHz, FREQ_MIN, FREQ_MAX),
    gainDb: clamp(band.gainDb, -GAIN_MAX_DB, GAIN_MAX_DB),
    q: clamp(band.q, Q_MIN, Q_MAX),
  };
}

export function formatHz(hz: number): string {
  if (hz < 1000) return `${hz < 100 ? trim(hz.toFixed(1)) : Math.round(hz)} Hz`;
  return `${trim((hz / 1000).toFixed(hz >= 10000 ? 1 : 2))} kHz`;
}

export function formatDb(db: number): string {
  const sign = db > 0.04 ? '+' : db < -0.04 ? '−' : '';
  return `${sign}${Math.abs(db).toFixed(1)} dB`;
}

const KIND_NAMES: Record<FilterKind, string> = {
  peaking: 'Bell',
  lowshelf: 'Low shelf',
  highshelf: 'High shelf',
  highpass: 'High-pass 12 dB/oct',
  highpass24: 'High-pass 24 dB/oct',
};

export function describeBand(index: number, band: ProcessorSpec): string {
  if (band.kind === 'highpass' || band.kind === 'highpass24') {
    return `Band ${index + 1}, ${KIND_NAMES[band.kind]}, ${formatHz(band.frequencyHz)}`;
  }
  const q = band.kind === 'peaking' ? `, Q ${band.q.toFixed(2)}` : '';
  return `Band ${index + 1}, ${KIND_NAMES[band.kind]}, ${formatHz(band.frequencyHz)}, ${formatDb(band.gainDb)}${q}`;
}

function trim(text: string): string {
  return text.includes('.') ? text.replace(/\.?0+$/, '') : text;
}
