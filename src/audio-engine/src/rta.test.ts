import { describe, expect, it } from 'vitest';
import { bandLevels, layoutBands } from './rta';

const SAMPLE_RATE = 48000;
const FFT = 8192;
const BINS = FFT / 2;
const BIN_HZ = SAMPLE_RATE / FFT;

function levels(binPower: (hz: number) => number, centres: number[], octaves = 1 / 6): number[] {
  const bins = new Float32Array(BINS);
  for (let k = 0; k < BINS; k++) {
    const p = binPower(k * BIN_HZ);
    bins[k] = p > 0 ? 10 * Math.log10(p) : -Infinity;
  }
  const out = new Float32Array(centres.length);
  bandLevels(bins, layoutBands(centres, octaves, SAMPLE_RATE, FFT), out, new Float64Array(BINS + 1));
  return Array.from(out);
}

const centres = [63, 125, 250, 500, 1000, 2000, 4000, 8000, 16000];

describe('fractional-octave bands', () => {
  it('shows pink noise flat (power per bin falling 1/f)', () => {
    const result = levels((hz) => (hz > 0 ? 1e-6 / hz : 0), centres);
    const spread = Math.max(...result) - Math.min(...result);
    expect(spread).toBeLessThan(0.5);
  });

  it('shows white noise rising 3 dB per octave', () => {
    const result = levels(() => 1e-9, centres);
    for (let i = 1; i < result.length; i++) expect(result[i]! - result[i - 1]!).toBeCloseTo(3.01, 1);
  });

  it('wider bands collect more power: 1/3 octave is 3 dB above 1/6 octave for noise', () => {
    const sixth = levels(() => 1e-9, [1000], 1 / 6)[0]!;
    const third = levels(() => 1e-9, [1000], 1 / 3)[0]!;
    expect(third - sixth).toBeCloseTo(3.01, 1);
  });

  it('handles bands narrower than one bin without dropping to silence', () => {
    const result = levels(() => 1e-9, [25], 1 / 24);
    expect(Number.isFinite(result[0])).toBe(true);
    expect(result[0]).toBeGreaterThan(-200);
  });

  it('puts a single-bin tone into the band that contains it', () => {
    const toneBin = Math.round(1000 / BIN_HZ);
    const result = levels((hz) => (Math.round(hz / BIN_HZ) === toneBin ? 1e-3 : 0), [500, 1000, 2000]);
    expect(result[1]).toBeGreaterThan(result[0]! + 100);
    expect(result[1]).toBeGreaterThan(result[2]! + 100);
  });
});
