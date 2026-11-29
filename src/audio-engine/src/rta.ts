// Fractional-octave real-time analyzer bands (ADR-0010).
//
// The AnalyserNode returns one dB value per FFT bin (constant bandwidth). Summing the
// power of all bins inside each fractional-octave band gives the classic RTA view, where
// pink noise (equal energy per octave) reads flat. Bands narrower than a bin at low
// frequencies are handled by integrating the power density over fractional bin widths.

/** Mean square of the Blackman window the AnalyserNode applies: a0² + a1²/2 + a2²/2. */
export const BLACKMAN_MEAN_SQUARE = 0.42 * 0.42 + (0.5 * 0.5) / 2 + (0.08 * 0.08) / 2;

/**
 * Converts the one-sided, windowed bin magnitudes back to signal power:
 * the bins sum to about meanSquare(window) / 2 of the signal power (Parseval).
 */
const POWER_CORRECTION = 2 / BLACKMAN_MEAN_SQUARE;

export interface BandLayout {
  /** Lower band edge as a fractional bin position. */
  readonly lo: Float64Array;
  /** Upper band edge as a fractional bin position. */
  readonly hi: Float64Array;
}

/** Band edges for each centre frequency, `smoothingOctaves` wide. */
export function layoutBands(
  centres: ArrayLike<number>,
  smoothingOctaves: number,
  sampleRate: number,
  fftSize: number,
): BandLayout {
  const binHz = sampleRate / fftSize;
  const half = Math.pow(2, smoothingOctaves / 2);
  const lo = new Float64Array(centres.length);
  const hi = new Float64Array(centres.length);
  for (let i = 0; i < centres.length; i++) {
    const c = centres[i] ?? 0;
    lo[i] = c / half / binHz;
    hi[i] = (c * half) / binHz;
  }
  return { lo, hi };
}

/**
 * Band levels in dB (signal power per band) from AnalyserNode frequency data.
 * `scratch` must have room for binsDb.length + 1 values; it holds the power prefix sums.
 */
export function bandLevels(binsDb: Float32Array, layout: BandLayout, outDb: Float32Array, scratch: Float64Array): void {
  const n = binsDb.length;
  scratch[0] = 0;
  for (let k = 0; k < n; k++) {
    const db = binsDb[k] ?? -Infinity;
    scratch[k + 1] = (scratch[k] ?? 0) + (Number.isFinite(db) ? Math.pow(10, db / 10) : 0);
  }

  // Cumulative power up to fractional bin position x; bin k covers [k - 0.5, k + 0.5].
  const cumulative = (x: number): number => {
    const y = Math.min(Math.max(x + 0.5, 0), n);
    const whole = Math.floor(y);
    const base = scratch[whole] ?? 0;
    if (whole >= n) return base;
    const binPower = (scratch[whole + 1] ?? 0) - base;
    return base + (y - whole) * binPower;
  };

  for (let i = 0; i < outDb.length; i++) {
    const power = (cumulative(layout.hi[i] ?? 0) - cumulative(layout.lo[i] ?? 0)) * POWER_CORRECTION;
    outDb[i] = 10 * Math.log10(Math.max(power, 1e-20));
  }
}
