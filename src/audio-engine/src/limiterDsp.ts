// No imports: this module is bundled into the AudioWorklet, which should stay self-contained.

export interface LimiterOptions {
  /** Highest sample value allowed at the output, in dBFS. */
  ceilingDb: number;
  lookaheadMs: number;
  releaseMs: number;
}

/** Name the worklet registers; the engine keeps a copy (engine.test.ts checks they match). */
export const LIMITER_PROCESSOR = 'headroom-limiter';

export const DEFAULT_LIMITER: LimiterOptions = { ceilingDb: -1, lookaheadMs: 2, releaseMs: 80 };

/**
 * Look-ahead brick-wall peak limiter (ADR-0008).
 *
 * For every sample it computes the gain that would keep it at the ceiling, takes the minimum
 * of that over the look-ahead window, and smooths the result with a moving average of the same
 * length. The audio is delayed by the look-ahead, so by the time a peak leaves the delay line
 * the gain has already ramped down to it: no sample exceeds the ceiling, and there is no hard
 * gain step. Release is exponential. Channels are linked, so the stereo image does not shift.
 */
export class PeakLimiter {
  readonly ceiling: number;
  readonly lookahead: number;

  private readonly delay: Float32Array[];
  /** Ring of per-sample target gains, lookahead + 1 long. */
  private readonly targets: Float32Array;
  /** Ring of windowed minimums, lookahead long, averaged into the smoothed gain. */
  private readonly minimums: Float32Array;
  private readonly releaseCoefficient: number;
  private minimumSum: number;
  private targetIndex = 0;
  private minimumIndex = 0;
  private delayIndex = 0;
  private samplesSinceResync = 0;
  private gain = 1;

  constructor(sampleRate: number, options: LimiterOptions = DEFAULT_LIMITER, channels = 2) {
    this.ceiling = Math.pow(10, options.ceilingDb / 20);
    this.lookahead = Math.max(1, Math.round((options.lookaheadMs / 1000) * sampleRate));
    this.delay = Array.from({ length: channels }, () => new Float32Array(this.lookahead));
    this.targets = new Float32Array(this.lookahead + 1).fill(1);
    this.minimums = new Float32Array(this.lookahead).fill(1);
    this.minimumSum = this.lookahead;
    this.releaseCoefficient = 1 - Math.exp(-1 / ((options.releaseMs / 1000) * sampleRate));
  }

  /** Current gain applied to the output (1 = no reduction). */
  get currentGain(): number {
    return this.gain;
  }

  /** Processes one block. Missing input channels are treated as silence. */
  process(input: readonly Float32Array[], output: Float32Array[]): void {
    const frames = output[0]?.length ?? 0;
    const channels = Math.min(output.length, this.delay.length);

    for (let i = 0; i < frames; i++) {
      let peak = 0;
      for (let c = 0; c < channels; c++) {
        const x = Math.abs(input[c]?.[i] ?? 0);
        if (x > peak) peak = x;
      }

      this.targets[this.targetIndex] = peak > this.ceiling ? this.ceiling / peak : 1;
      this.targetIndex = (this.targetIndex + 1) % this.targets.length;

      let windowMin = 1;
      for (const t of this.targets) if (t < windowMin) windowMin = t;

      this.minimumSum += windowMin - (this.minimums[this.minimumIndex] ?? 1);
      this.minimums[this.minimumIndex] = windowMin;
      this.minimumIndex = (this.minimumIndex + 1) % this.minimums.length;
      if (++this.samplesSinceResync >= 4096) this.resync();

      const smoothed = Math.min(1, this.minimumSum / this.lookahead);
      this.gain = smoothed < this.gain ? smoothed : this.gain + (smoothed - this.gain) * this.releaseCoefficient;

      for (let c = 0; c < channels; c++) {
        const line = this.delay[c]!;
        const delayed = line[this.delayIndex] ?? 0;
        line[this.delayIndex] = input[c]?.[i] ?? 0;
        const y = delayed * this.gain;
        output[c]![i] = y > this.ceiling ? this.ceiling : y < -this.ceiling ? -this.ceiling : y;
      }
      this.delayIndex = (this.delayIndex + 1) % this.lookahead;
    }
  }

  /** Recomputes the running sum to stop floating-point drift. */
  private resync(): void {
    let sum = 0;
    for (const m of this.minimums) sum += m;
    this.minimumSum = sum;
    this.samplesSinceResync = 0;
  }
}
