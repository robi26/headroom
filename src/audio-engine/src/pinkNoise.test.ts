import { describe, expect, it } from 'vitest';
import { fillPinkNoise, PINK_NOISE_RMS_DBFS } from './pinkNoise';
import { gainToDb, rms } from './decibels';
import { seededRandom } from './random';

describe('fillPinkNoise', () => {
  const length = 48000 * 2;

  it('is scaled to the reference RMS level', () => {
    const out = new Float32Array(length);
    fillPinkNoise(out, seededRandom(1));
    expect(gainToDb(rms(out))).toBeCloseTo(PINK_NOISE_RMS_DBFS, 1);
  });

  it('never clips', () => {
    const out = new Float32Array(length);
    fillPinkNoise(out, seededRandom(2));
    const peak = out.reduce((max, s) => Math.max(max, Math.abs(s)), 0);
    expect(peak).toBeLessThan(1);
  });

  it('is reproducible with the same seed', () => {
    const a = new Float32Array(1024);
    const b = new Float32Array(1024);
    fillPinkNoise(a, seededRandom(42));
    fillPinkNoise(b, seededRandom(42));
    expect(Array.from(a)).toEqual(Array.from(b));
  });

  it('has more energy in low than in high frequencies, unlike white noise', () => {
    // Lag-1 autocorrelation: about 0 for white noise, clearly positive for pink noise.
    const out = new Float32Array(length);
    fillPinkNoise(out, seededRandom(3));
    let num = 0;
    let den = 0;
    for (let i = 1; i < out.length; i++) {
      num += (out[i] ?? 0) * (out[i - 1] ?? 0);
      den += (out[i] ?? 0) ** 2;
    }
    expect(num / den).toBeGreaterThan(0.5);
  });
});
