import { fillPinkNoise } from './pinkNoise';
import { dbToGain } from './decibels';
import type { MonitorPath, ProcessorSpec, SourceSpec } from './types';

/** A/B crossfade and play/stop/source-change fade length (ADR-0003, ADR-0008). */
export const FADE_SECONDS = 0.02;
/** setTargetAtTime reaches ~95 % after three time constants. */
export const TIME_CONSTANT = FADE_SECONDS / 3;
/** A fading voice is stopped after this long: nine time constants, about -78 dB. */
export const RELEASE_SECONDS = FADE_SECONDS * 3;
/** Output level before calibration exists (ADR-0008). */
const DEFAULT_OUTPUT_DB = -6;
/** A full-scale sine is loud: keep it near the pink noise reference level (-18 dBFS RMS). */
const SINE_LEVEL_DB = -18 + 3;
const PINK_NOISE_SECONDS = 10;

/** One playing source with its own gain, so it can fade in and out independently. */
interface Voice {
  node: AudioScheduledSourceNode;
  gain: GainNode;
}

export type ContextFactory = () => AudioContext;

/**
 * Signal flow (ADR-0003):
 *
 *   voice (source -> gain) -> input -+-> gainA ---------------------+-> master -> safety limiter -> destination
 *                                    +-> chain (biquads) -> gainB --+
 *
 * Both paths always run; A/B switching only crossfades gainA and gainB, so the
 * playback position is identical and there are no clicks. Play, stop and source
 * changes fade the voice's own gain; an outgoing voice keeps fading out on its own
 * while a new one fades in, so quick stop/play or source switches never cut or overlap
 * at full level.
 */
export class AudioEngine {
  private ctx: AudioContext | null = null;
  private input!: GainNode;
  private gainA!: GainNode;
  private gainB!: GainNode;
  private master!: GainNode;
  private chain: BiquadFilterNode[] = [];
  private chainSpecs: ProcessorSpec[] = [];
  private voice: Voice | null = null;
  private pinkBuffer: AudioBuffer | null = null;
  private sourceSpec: SourceSpec = { kind: 'pink', frequencyHz: 1000 };
  private monitor: MonitorPath = 'a';

  constructor(private readonly createContext: ContextFactory = () => new AudioContext({ latencyHint: 'interactive' })) {}

  /** Creates or resumes the AudioContext. Must be called from a user gesture (autoplay policy). */
  async start(): Promise<void> {
    if (!this.ctx) this.build(this.createContext());
    await this.ctx!.resume();
  }

  get isPlaying(): boolean {
    return this.voice !== null;
  }

  /** Changes what plays. While playing, the old source fades out as the new one fades in. */
  setSource(spec: SourceSpec): void {
    this.sourceSpec = { ...spec };
    if (this.voice) {
      this.release(this.voice);
      this.voice = this.attack();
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
    this.requireContext();
    if (this.voice) return;
    this.voice = this.attack();
  }

  stop(): void {
    if (!this.ctx || !this.voice) return;
    this.release(this.voice);
    this.voice = null;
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
    this.master.gain.value = dbToGain(DEFAULT_OUTPUT_DB);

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

  /** Starts a new voice for the current source and fades it in. */
  private attack(): Voice {
    const ctx = this.requireContext();
    const t = ctx.currentTime;
    const gain = ctx.createGain();
    gain.gain.value = 0;
    gain.gain.setValueAtTime(0, t);

    let node: AudioScheduledSourceNode;
    let level: number;
    if (this.sourceSpec.kind === 'sine') {
      const osc = ctx.createOscillator();
      osc.frequency.value = this.sourceSpec.frequencyHz;
      node = osc;
      level = dbToGain(SINE_LEVEL_DB);
    } else {
      const src = ctx.createBufferSource();
      src.buffer = this.pinkNoiseBuffer(ctx);
      src.loop = true;
      node = src;
      level = 1;
    }

    node.connect(gain).connect(this.input);
    node.start(t);
    gain.gain.setTargetAtTime(level, t, TIME_CONSTANT);
    return { node, gain };
  }

  /** Fades a voice out and stops it once it is inaudible. It no longer belongs to the engine. */
  private release(voice: Voice): void {
    const t = this.requireContext().currentTime;
    // No cancelScheduledValues: the new target event takes over from the current value,
    // even when the voice is released in the same tick it started (its fade-in is kept as history).
    voice.gain.gain.setTargetAtTime(0, t, TIME_CONSTANT);
    voice.node.onended = () => {
      voice.node.disconnect();
      voice.gain.disconnect();
    };
    voice.node.stop(t + RELEASE_SECONDS);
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
