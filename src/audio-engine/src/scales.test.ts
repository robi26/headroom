import { describe, expect, it } from 'vitest';
import { clampBand, describeBand, formatDb, formatHz, freqToUnit, unitToFreq } from './scales';
import { roundFrequency } from './widgets/analyzerPlot';

describe('scales', () => {
  it('maps 20 Hz to 0, 20 kHz to 1 and 632 Hz to the middle of the log axis', () => {
    expect(freqToUnit(20)).toBeCloseTo(0, 10);
    expect(freqToUnit(20000)).toBeCloseTo(1, 10);
    expect(freqToUnit(Math.sqrt(20 * 20000))).toBeCloseTo(0.5, 10);
  });

  it('round-trips positions', () => {
    for (const hz of [31.5, 440, 1234, 15000]) expect(unitToFreq(freqToUnit(hz))).toBeCloseTo(hz, 6);
  });

  it('formats like the C# side', () => {
    expect(formatHz(31.5)).toBe('31.5 Hz');
    expect(formatHz(80)).toBe('80 Hz');
    expect(formatHz(250)).toBe('250 Hz');
    expect(formatHz(1200)).toBe('1.2 kHz');
    expect(formatHz(12500)).toBe('12.5 kHz');
    expect(formatDb(6)).toBe('+6.0 dB');
    expect(formatDb(-3.25)).toBe('−3.3 dB');
    expect(formatDb(0)).toBe('0.0 dB');
  });

  it('clamps bands to the EQ limits', () => {
    expect(clampBand({ kind: 'peaking', frequencyHz: 5, gainDb: 40, q: 99 })).toEqual({
      kind: 'peaking',
      frequencyHz: 20,
      gainDb: 18,
      q: 12,
    });
  });

  it('describes a band for screen readers', () => {
    expect(describeBand(1, { kind: 'peaking', frequencyHz: 1000, gainDb: -3, q: 1.41 })).toBe(
      'Band 2, Bell, 1 kHz, −3.0 dB, Q 1.41',
    );
  });

  it('rounds dragged frequencies to a resolution that fits the range', () => {
    expect(roundFrequency(63.27)).toBeCloseTo(63.3, 10);
    expect(roundFrequency(437.6)).toBe(438);
    expect(roundFrequency(4234)).toBe(4230);
  });
});
