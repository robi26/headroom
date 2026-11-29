import { describe, expect, it } from 'vitest';
import { dbToGain, gainToDb } from './decibels';

describe('decibels', () => {
  it('converts 0 dB to unity gain', () => expect(dbToGain(0)).toBe(1));
  it('converts -6 dB to about half amplitude', () => expect(dbToGain(-6)).toBeCloseTo(0.501, 3));
  it('round-trips', () => expect(gainToDb(dbToGain(-18))).toBeCloseTo(-18, 10));
});
