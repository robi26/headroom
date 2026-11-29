import { fillPinkNoise } from './pinkNoise';
import { dbToGain } from './decibels';
import type { MonitorPath, ProcessorSpec, SourceSpec } from './types';

/** A/B crossfade and play/stop fade length (ADR-0003, ADR-0008). */
const FADE_SECONDS = 0.02;
/** setTargetAtTime reaches ~95 % after three time constants. */
const TIME_CONSTANT = FADE_SECONDS / 3;
/** Output level before calibration exists (ADR-0008). */
const DEFAULT_OUTPUT_DB = -6;
const PINK_NOISE_SECONDS = 10;

/**
 * Signal flow (ADR-0003):
 *
 *   source -> input -+-> gainA ---------------------+-> master -> safety limiter -> destination
 *                    +-> chain (biquads) -> gainB --+
 *
 * Both paths always run; A/B switching only crossfades gainA and gainB, so the
 * playback position is identical and there are no clicks.
 */
export class AudioEngine {
  private ctx: AudioContext | null = null;
  private input!: GainNode;
  private gainA!: GainNode;
  private gainB!: GainNode;
  private master!: GainNode;
  private chain: BiquadFilterNode[] = [];
  private chainSpecs: ProcessorSpec[] = [];
  private source: AudioScheduledSourceNode | null = null;
  private pinkBuffer: AudioBuffer | null = null;
  private sourceSpec: SourceSpec = { kind: 'pink', frequencyHz: 1000 };
  private monitor: MonitorPath = 'a';
  private outputDb = DEFAULT_OUTPUT_DB;

  /** Creates or resumes the AudioContext. Must be called from a user gesture (autoplay policy). */
  async start(): Promise<void> {
    if (!this.ctx) this.build(new AudioContext({ latencyHint: 'interactive' }));
    await this.ctx!.resume();
  }

  get isPlaying(): boolean {
    return this.source !== null;
  }

  setSource(spec: SourceSpec): void {
    this.sourceSpec = { ...spec };
    if (this.source) {
      this.stopSource(this.ctx!.currentTime);
      this.startSource();
    }
  }

  /** Sets the processing chain of path B. Same shape: parameters glide; new shape: chain is rebuilt. */
  setChain(chain: ProcessorSpec[]): void {
    const ctx = this.requireContext();
    const sameShape =
      chain.length === this.chainSpecs.length && chain.every((p, i) => p.kind === this.chainSpecs[i]?.kind);

    if (sameShape) {
      chain.forEach((spec, i) => this.applyParams(this.chain[i]!, spec, ctx.currentTime));
    } else {
      this.rebuildChain(chain);
    }
    this.chainSpecs = chain.map((p) => ({ ...p }));
  }

  setMonitor(path: MonitorPath): void {
    const ctx = this.requireContext();
    this.monitor = path;
    const t = ctx.currentTime;
    this.gainA.gain.setTargetAtTime(path === 'a' ? 1 : 0, t, TIME_CONSTANT);
    this.gainB.gain.setTargetAtTime(path === 'b' ? 1 : 0, t, TIME_CONSTANT);
  }

  play(): void {
    const ctx = this.requireContext();
    if (this.source) return;
    this.startSource();
    const t = ctx.currentTime;
    this.master.gain.cancelScheduledValues(t);
    this.master.gain.setValueAtTime(0, t);
    this.master.gain.setTargetAtTime(dbToGain(this.outputDb), t, TIME_CONSTANT);
  }

  stop(): void {
    if (!this.ctx || !this.source) return;
    const t = this.ctx.currentTime;
    this.master.gain.setTargetAtTime(0, t, TIME_CONSTANT);
    this.stopSource(t + FADE_SECONDS * 3);
  }

  async dispose(): Promise<void> {
    this.stop();
    await this.ctx?.close();
    this.ctx = null;
  }

  private build(ctx: AudioContext): void {
    this.ctx = ctx;
    this.input = ctx.createGain();
    this.gainA = ctx.createGain();
    this.gainB = ctx.createGain();
    this.master = ctx.createGain();
    this.gainA.gain.value = this.monitor === 'a' ? 1 : 0;
    this.gainB.gain.value = this.monitor === 'b' ? 1 : 0;
    this.master.gain.value = 0;

    this.input.connect(this.gainA);
    this.rebuildChain(this.chainSpecs);
    this.gainA.connect(this.master);
    this.gainB.connect(this.master);
    this.master.connect(createSafetyLimiter(ctx)).connect(ctx.destination);
  }

  private rebuildChain(chain: ProcessorSpec[]): void {
    const ctx = this.requireContext();
    this.input.disconnect();
    this.chain.forEach((node) => node.disconnect());

    this.chain = chain.map((spec) => {
      const node = ctx.createBiquadFilter();
      node.type = spec.kind;
      this.applyParams(node, spec, null);
      return node;
    });

    this.input.connect(this.gainA);
    let previous: AudioNode = this.input;
    for (const node of this.chain) {
      previous.connect(node);
      previous = node;
    }
    previous.connect(this.gainB);
  }

  private applyParams(node: BiquadFilterNode, spec: ProcessorSpec, at: number | null): void {
    const set = (param: AudioParam, value: number) =>
      at === null ? (param.value = value) : param.setTargetAtTime(value, at, TIME_CONSTANT);
    set(node.frequency, spec.frequencyHz);
    set(node.gain, spec.gainDb);
    set(node.Q, spec.q);
  }

  private startSource(): void {
    const ctx = this.requireContext();
    let node: AudioScheduledSourceNode;
    if (this.sourceSpec.kind === 'sine') {
      const osc = ctx.createOscillator();
      osc.frequency.value = this.sourceSpec.frequencyHz;
      // A full-scale sine is loud: keep it at the pink noise reference level (-18 dBFS RMS).
      const trim = ctx.createGain();
      trim.gain.value = dbToGain(-18 + 3);
      osc.connect(trim).connect(this.input);
      node = osc;
    } else {
      const src = ctx.createBufferSource();
      src.buffer = this.pinkNoiseBuffer(ctx);
      src.loop = true;
      src.connect(this.input);
      node = src;
    }
    node.start();
    this.source = node;
  }

  private stopSource(when: number): void {
    const node = this.source;
    if (!node) return;
    this.source = null;
    node.stop(when);
    node.onended = () => node.disconnect();
  }

  private pinkNoiseBuffer(ctx: AudioContext): AudioBuffer {
    if (this.pinkBuffer && this.pinkBuffer.sampleRate === ctx.sampleRate) return this.pinkBuffer;
    const buffer = ctx.createBuffer(1, Math.round(ctx.sampleRate * PINK_NOISE_SECONDS), ctx.sampleRate);
    fillPinkNoise(buffer.getChannelData(0));
    this.pinkBuffer = buffer;
    return buffer;
  }

  private requireContext(): AudioContext {
    if (!this.ctx) throw new Error('Audio is not started. Call start() from a user gesture first.');
    return this.ctx;
  }
}

/**
 * Master safety stage (ADR-0008). A fast, hard-kneed compressor as a stand-in;
 * to be replaced by a true brick-wall limiter in an AudioWorklet.
 */
function createSafetyLimiter(ctx: AudioContext): DynamicsCompressorNode {
  const limiter = ctx.createDynamicsCompressor();
  limiter.threshold.value = -3;
  limiter.knee.value = 0;
  limiter.ratio.value = 20;
  limiter.attack.value = 0.001;
  limiter.release.value = 0.1;
  return limiter;
}
