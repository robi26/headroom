import { describe, expect, it } from 'vitest';
import { DEFAULT_LIMITER, PeakLimiter } from './limiterDsp';
import { dbToGain } from './decibels';
import { seededRandom } from './random';

const SAMPLE_RATE = 48000;
const BLOCK = 128;

function run(limiter: PeakLimiter, left: Float32Array, right = left): [Float32Array, Float32Array] {
  const outL = new Float32Array(left.length);
  const outR = new Float32Array(left.length);
  for (let i = 0; i < left.length; i += BLOCK) {
    const end = Math.min(i + BLOCK, left.length);
    const oL = outL.subarray(i, end);
    const oR = outR.subarray(i, end);
    limiter.process([left.subarray(i, end), right.subarray(i, end)], [oL, oR]);
  }
  return [outL, outR];
}

const peak = (x: Float32Array) => x.reduce((m, s) => Math.max(m, Math.abs(s)), 0);

describe('PeakLimiter', () => {
  const ceiling = dbToGain(DEFAULT_LIMITER.ceilingDb);

  it('never lets a sample exceed the ceiling, even for loud random peaks', () => {
    const random = seededRandom(7);
    const input = Float32Array.from({ length: SAMPLE_RATE }, () => (random() * 2 - 1) * 4);
    const [left, right] = run(new PeakLimiter(SAMPLE_RATE), input);
    expect(peak(left)).toBeLessThanOrEqual(ceiling + 1e-7);
    expect(peak(right)).toBeLessThanOrEqual(ceiling + 1e-7);
  });

  it('reaches the reduction before the peak leaves the delay, so no sample is clipped', () => {
    const input = new Float32Array(4800).fill(0.1);
    input[2400] = 3;
    const limiter = new PeakLimiter(SAMPLE_RATE);
    const [out] = run(limiter, input);
    const at = 2400 + limiter.lookahead;
    expect(Math.abs(out[at]!)).toBeCloseTo(ceiling, 5);
    // Softly ramped down, not a single-sample step.
    expect(out[at - limiter.lookahead / 2]!).toBeLessThan(0.1);
    expect(out[at - limiter.lookahead / 2]!).toBeGreaterThan(0.1 * (ceiling / 3));
  });

  it('passes quiet audio unchanged, delayed by the look-ahead', () => {
    const input = Float32Array.from({ length: 4800 }, (_, i) => 0.25 * Math.sin((2 * Math.PI * 440 * i) / SAMPLE_RATE));
    const limiter = new PeakLimiter(SAMPLE_RATE);
    const [out] = run(limiter, input);
    for (let i = limiter.lookahead; i < input.length; i++) expect(out[i]).toBeCloseTo(input[i - limiter.lookahead]!, 6);
  });

  it('links the channels so the stereo image stays put', () => {
    const left = new Float32Array(2400).fill(0.2);
    const right = new Float32Array(2400).fill(0.2);
    right[1200] = 2;
    const limiter = new PeakLimiter(SAMPLE_RATE);
    const [outL] = run(limiter, left, right);
    expect(outL[1200 + limiter.lookahead]!).toBeLessThan(0.2 * 0.6);
  });

  it('releases back to unity gain after the peak', () => {
    const input = new Float32Array(SAMPLE_RATE).fill(0.1);
    input[100] = 3;
    const limiter = new PeakLimiter(SAMPLE_RATE);
    run(limiter, input);
    expect(limiter.currentGain).toBeGreaterThan(0.999);
  });
});
