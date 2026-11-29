import { dbToGain, rms } from './decibels';

/** Reference level for generated pink noise, also used for level calibration (ADR-0008). */
export const PINK_NOISE_RMS_DBFS = -18;

/**
 * Fills `out` with pink noise (equal energy per octave) using Paul Kellet's refined filter,
 * then scales it to {@link PINK_NOISE_RMS_DBFS} RMS.
 */
export function fillPinkNoise(out: Float32Array, random: () => number = Math.random): void {
  let b0 = 0, b1 = 0, b2 = 0, b3 = 0, b4 = 0, b5 = 0, b6 = 0;
  for (let i = 0; i < out.length; i++) {
    const white = random() * 2 - 1;
    b0 = 0.99886 * b0 + white * 0.0555179;
    b1 = 0.99332 * b1 + white * 0.0750759;
    b2 = 0.969 * b2 + white * 0.153852;
    b3 = 0.8665 * b3 + white * 0.3104856;
    b4 = 0.55 * b4 + white * 0.5329522;
    b5 = -0.7616 * b5 - white * 0.016898;
    out[i] = b0 + b1 + b2 + b3 + b4 + b5 + b6 + white * 0.5362;
    b6 = white * 0.115926;
  }

  const current = rms(out);
  if (current === 0) return;
  const scale = dbToGain(PINK_NOISE_RMS_DBFS) / current;
  for (let i = 0; i < out.length; i++) out[i] = (out[i] ?? 0) * scale;
}
