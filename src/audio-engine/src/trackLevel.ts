import { PINK_NOISE_RMS_DBFS } from './pinkNoise';

/** Most a quiet track is turned up; more would mostly raise its noise floor. */
export const TRACK_MAX_BOOST_DB = 12;
export const TRACK_MAX_CUT_DB = -30;

/**
 * Gain that brings a track to the pink-noise reference level (ADR-0008), so switching between
 * pink noise and a loudly mastered song doesn't jump in level. Measured as RMS over all channels.
 * Returns null for a silent file.
 */
export function trackLevelCorrectionDb(channels: readonly Float32Array[]): number | null {
  let sum = 0;
  let count = 0;
  for (const channel of channels) {
    for (let i = 0; i < channel.length; i++) {
      const v = channel[i] ?? 0;
      sum += v * v;
    }
    count += channel.length;
  }
  if (count === 0 || sum === 0) return null;
  const rmsDb = 10 * Math.log10(sum / count);
  const gain = PINK_NOISE_RMS_DBFS - rmsDb;
  return Math.round(Math.min(TRACK_MAX_BOOST_DB, Math.max(TRACK_MAX_CUT_DB, gain)) * 10) / 10;
}
