import { describe, expect, it } from 'vitest';
import { trackLevelCorrectionDb } from './trackLevel';

const constant = (value: number, length = 1000) => new Float32Array(length).fill(value);

describe('trackLevelCorrectionDb', () => {
  it('brings a track to the -18 dBFS RMS reference', () => {
    // A square wave at ±0.5 has an RMS of -6 dBFS.
    const square = Float32Array.from({ length: 1000 }, (_, i) => (i % 2 ? 0.5 : -0.5));
    expect(trackLevelCorrectionDb([square, square])).toBeCloseTo(-12, 1);
  });

  it('measures all channels together', () => {
    // One channel at -6 dBFS, one silent: -9 dBFS overall.
    expect(trackLevelCorrectionDb([constant(0.5), constant(0)])).toBeCloseTo(-9, 1);
  });

  it('limits the boost for very quiet files and reports silence', () => {
    expect(trackLevelCorrectionDb([constant(0.001)])).toBe(12);
    expect(trackLevelCorrectionDb([constant(0)])).toBeNull();
    expect(trackLevelCorrectionDb([])).toBeNull();
  });
});
