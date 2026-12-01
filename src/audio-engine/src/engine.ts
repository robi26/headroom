import { fillPinkNoise } from './pinkNoise';
import { dbToGain } from './decibels';
import { clamp } from './scales';
import type { EngineStatus, FilterKind, LimiterKind, MonitorPath, ProcessorSpec, RingSpec, SourceSpec } from './types';

/** A/B crossfade and play/stop/source-change fade length (ADR-0003, ADR-0008). */
export const FADE_SECONDS = 0.02;
/** setTargetAtTime reaches ~95 % after three time constants. */
export const TIME_CONSTANT = FADE_SECONDS / 3;
/** A fading voice is stopped after this long: nine time constants, about -78 dB. */
export const RELEASE_SECONDS = FADE_SECONDS * 3;
/** Output level until the listening setup sets one (ADR-0008). */
export const DEFAULT_OUTPUT_DB = -6;
export const OUTPUT_DB_MIN = -40;
export const OUTPUT_DB_MAX = 0;
/** Loudness matching (ADR-0008) only ever corrects a few dB; anything larger is a bug upstream. */
export const LEVEL_MATCH_DB_LIMIT = 24;
/** A full-scale sine is loud: keep it near the pink noise reference level (-18 dBFS RMS). */
export const SINE_LEVEL_DB = -18 + 3;
/** Glide for tone frequency changes: fast enough to follow a slider, slow enough not to click. */
export const FREQUENCY_TIME_CONSTANT = 0.015;
/**
 * The graph runs at this rate whatever the device uses (the browser resamples at the output), so
 * filter responses match what .NET computes, e.g. loudness matching in LoudnessMatch.cs.
 */
export const GRAPH_SAMPLE_RATE = 48000;
const PINK_NOISE_SECONDS = 10;
/** Stage Qs of a 4th-order Butterworth high-pass (24 dB/oct); C#: HighPass.Butterworth4Qs. */
export const BUTTERWORTH4_QS = [0.5412, 1.3066];
const RING_FADE_IN_SECONDS = 0.05;
const ANALYSER_FFT_SIZE = 8192;
const METER_FFT_SIZE = 2048;

/** Must match LIMITER_PROCESSOR in limiterDsp.ts (checked by a test). */
export const LIMITER_PROCESSOR_NAME = 'headroom-limiter';
const LIMITER_MODULE_FILE = 'limiter-worklet.js';

/** One playing source with its own gain, so it can fade in and out independently. */
interface Voice {
  node: AudioScheduledSourceNode;
  gain: GainNode;
  /** Set for sine voices, so the frequency can glide. */
  frequency: AudioParam | null;
}

export type ContextFactory = () => AudioContext;
export type ArrayBufferLoader = (url: string) => Promise<ArrayBuffer>;

export interface EngineDependencies {
  createContext?: ContextFactory;
  loadArrayBuffer?: ArrayBufferLoader;
}

export interface Analysers {
  /** Path A (reference): the dry input. */
  a: AnalyserNode;
  /** Path B: after the processing chain. */
  b: AnalyserNode;
  /** What leaves the speakers, after the master level and limiter. */
  output: AnalyserNode;
}

/**
 * Signal flow (ADR-0003):
 *
 *   voice (source -> gain) -> input -+-> gainA ---------------------+-> master -> limiter -> destination
 *                                    |                              |                    \-> analyser out
 *                                    +-> chain (biquads) -> gainB --+
 *                                    \-> analyser A    \-> analyser B
 *
 * Both paths always run; A/B switching only crossfades gainA and gainB, so the playback
 * position is identical and there are no clicks. Play, stop and source changes fade the
 * voice's own gain; an outgoing voice keeps fading out on its own while a new one fades in.
 *
 * prepare() builds the graph with the context still suspended, so widgets can attach to the
 * analysers and read filter responses before the user presses play; start() resumes it from
 * a user gesture (autoplay policy).
 */
export class AudioEngine {
  private ctx: AudioContext | null = null;
  private preparing: Promise<void> | null = null;
  private input!: GainNode;
  private gainA!: GainNode;
  private gainB!: GainNode;
  private master!: GainNode;
  private analysers: Analysers | null = null;
  private limiterKind: LimiterKind = 'fallback';
  /** One entry per processor; a 24 dB/oct high-pass has two stages. */
  private chain: BiquadFilterNode[][] = [];
  private chainSpecs: ProcessorSpec[] = [];
  private voice: Voice | null = null;
  private pinkBuffer: AudioBuffer | null = null;
  private readonly clipLoads = new Map<string, Promise<AudioBuffer>>();
  private readonly clips = new Map<string, AudioBuffer>();
  private sourceSpec: SourceSpec = { kind: 'pink', frequencyHz: 1000 };
  private monitor: MonitorPath = 'a';
  private outputDb = DEFAULT_OUTPUT_DB;
  private levelMatchDb = 0;
  private readonly createContext: ContextFactory;
  private readonly loadArrayBuffer: ArrayBufferLoader;

  constructor(dependencies: EngineDependencies = {}) {
    this.createContext = dependencies.createContext ?? createAudioContext;
    this.loadArrayBuffer = dependencies.loadArrayBuffer ?? fetchArrayBuffer;
  }

  /** Builds the audio graph with the context suspended. Safe to call more than once. */
  prepare(): Promise<void> {
    this.preparing ??= this.build().catch((error: unknown) => {
      this.preparing = null;
      throw error;
    });
    return this.preparing;
  }

  /** Prepares the graph and resumes the context. Must be called from a user gesture. */
  async start(): Promise<void> {
    await this.prepare();
    await this.ctx!.resume();
  }

  get isPlaying(): boolean {
    return this.voice !== null;
  }

  get sampleRate(): number {
    return this.ctx?.sampleRate ?? 48000;
  }

  /** Analysers for widgets; null until prepare() has finished. */
  getAnalysers(): Analysers | null {
    return this.analysers;
  }

  getStatus(): EngineStatus {
    return { limiter: this.limiterKind, sampleRate: this.sampleRate, state: this.ctx?.state ?? 'not-started' };
  }

  /** Changes what plays. While playing, the old source fades out as the new one fades in. */
  async setSource(spec: SourceSpec): Promise<void> {
    const next = { ...spec };
    if (next.kind === 'clip') {
      if (!next.url) throw new Error('A clip source needs a url.');
      if (this.ctx) await this.loadClip(this.ctx, next.url);
      this.forgetClipsExcept(next.url);
    }
    this.sourceSpec = next;
    if (this.voice) {
      this.release(this.voice);
      this.voice = this.attack();
    }
  }

  /** Glides the tone generator to a new frequency without restarting the voice. */
  setToneFrequency(frequencyHz: number): void {
    this.sourceSpec = { ...this.sourceSpec, frequencyHz };
    if (this.ctx && this.voice?.frequency) {
      this.voice.frequency.setTargetAtTime(frequencyHz, this.ctx.currentTime, FREQUENCY_TIME_CONSTANT);
    }
  }

  /** Sets the processing chain of path B. Same shape: parameters glide; new shape: chain is rebuilt. */
  setChain(chain: ProcessorSpec[]): void {
    const specs = chain.map((p) => ({ ...p }));
    if (this.ctx) {
      const sameShape =
        specs.length === this.chainSpecs.length && specs.every((p, i) => p.kind === this.chainSpecs[i]?.kind);
      if (sameShape) {
        specs.forEach((spec, i) => applyParams(this.chain[i]!, spec, (param, value) => this.glide(param, value)));
      } else {
        this.rebuildChain(specs);
      }
    }
    this.chainSpecs = specs;
  }

  getChain(): ProcessorSpec[] {
    return this.chainSpecs.map((p) => ({ ...p }));
  }

  /**
   * Magnitude response of the whole chain in dB at the given frequencies, from the real
   * BiquadFilterNodes (ADR-0010). Returns false when the graph is not prepared yet.
   */
  getChainResponse(frequencies: Float32Array<ArrayBuffer>, outDb: Float32Array): boolean {
    if (!this.ctx) return false;
    outDb.fill(0);
    const { magnitude, phase } = this.responseBuffers(frequencies.length);
    for (const node of this.chain.flat()) {
      node.getFrequencyResponse(frequencies, magnitude, phase);
      for (let i = 0; i < outDb.length; i++) outDb[i] = (outDb[i] ?? 0) + 20 * Math.log10(magnitude[i] ?? 1);
    }
    return true;
  }

  /**
   * Magnitude response in dB of bands that need not be in the chain, from scratch filter nodes that
   * are never connected. Lets the plot draw an EQ the audio doesn't reveal. False before prepare().
   */
  getSpecResponse(specs: readonly ProcessorSpec[], frequencies: Float32Array<ArrayBuffer>, outDb: Float32Array): boolean {
    const ctx = this.ctx;
    if (!ctx) return false;
    outDb.fill(0);
    const { magnitude, phase } = this.responseBuffers(frequencies.length);
    let used = 0;
    for (const spec of specs) {
      const nodes = Array.from({ length: stageCount(spec.kind) }, () => (this.scratch[used++] ??= ctx.createBiquadFilter()));
      applyParams(nodes, spec, setNow);
      for (const node of nodes) {
        node.getFrequencyResponse(frequencies, magnitude, phase);
        for (let j = 0; j < outDb.length; j++) outDb[j] = (outDb[j] ?? 0) + 20 * Math.log10(magnitude[j] ?? 1);
      }
    }
    return true;
  }

  private readonly scratch: BiquadFilterNode[] = [];

  /** Magnitude response of one band in dB. */
  getBandResponse(index: number, frequencies: Float32Array<ArrayBuffer>, outDb: Float32Array): boolean {
    const nodes = this.chain[index];
    if (!nodes) return false;
    const { magnitude, phase } = this.responseBuffers(frequencies.length);
    outDb.fill(0);
    for (const node of nodes) {
      node.getFrequencyResponse(frequencies, magnitude, phase);
      for (let i = 0; i < outDb.length; i++) outDb[i] = (outDb[i] ?? 0) + 20 * Math.log10(magnitude[i] ?? 1);
    }
    return true;
  }

  private magnitude = new Float32Array(0);
  private phase = new Float32Array(0);

  /** Scratch buffers for getFrequencyResponse, reused across animation frames. */
  private responseBuffers(length: number): { magnitude: Float32Array<ArrayBuffer>; phase: Float32Array<ArrayBuffer> } {
    if (this.magnitude.length !== length) {
      this.magnitude = new Float32Array(length);
      this.phase = new Float32Array(length);
    }
    return { magnitude: this.magnitude, phase: this.phase };
  }

  setMonitor(path: MonitorPath): void {
    this.monitor = path;
    if (!this.ctx) return;
    this.glide(this.gainA.gain, this.pathGain('a'));
    this.glide(this.gainB.gain, this.pathGain('b'));
  }

  /**
   * Gain of path B in dB so that A and B are equally loud (ADR-0008), computed per question by .NET.
   * 0 turns matching off. The analysers tap the paths before this gain, so spectra stay unchanged.
   */
  setLevelMatch(db: number): void {
    this.levelMatchDb = clamp(db, -LEVEL_MATCH_DB_LIMIT, LEVEL_MATCH_DB_LIMIT);
    if (this.ctx) this.glide(this.gainB.gain, this.pathGain('b'));
  }

  private pathGain(path: MonitorPath): number {
    if (path !== this.monitor) return 0;
    return path === 'b' ? dbToGain(this.levelMatchDb) : 1;
  }

  /** Master output level in dB, from the listening setup (ADR-0008). */
  setOutputLevel(db: number): void {
    this.outputDb = clamp(db, OUTPUT_DB_MIN, OUTPUT_DB_MAX);
    if (this.ctx) this.glide(this.master.gain, dbToGain(this.outputDb));
  }

  play(): void {
    this.requireContext();
    if (this.voice) return;
    this.voice = this.attack();
  }

  stop(): void {
    this.stopRing();
    if (!this.ctx || !this.voice) return;
    this.release(this.voice);
    this.voice = null;
  }

  /**
   * Starts a feedback-like ring (ADR-0013): a sine into the input, so it passes path B's chain and a
   * notch there can pull it. It fades in after the delay and grows until {@link stopRing}. A ring
   * already sounding is replaced.
   */
  startRing(spec: RingSpec): void {
    const ctx = this.requireContext();
    this.stopRing(0.02);
    const t = ctx.currentTime + Math.max(0, spec.delaySeconds);
    const startDb = Math.min(spec.startDb, spec.maxDb);
    const osc = ctx.createOscillator();
    osc.frequency.value = spec.frequencyHz;
    const gain = ctx.createGain();
    gain.gain.value = 0;
    gain.gain.setValueAtTime(0, t);
    gain.gain.linearRampToValueAtTime(dbToGain(startDb), t + RING_FADE_IN_SECONDS);
    const growSeconds = spec.growDbPerSecond > 0 ? (spec.maxDb - startDb) / spec.growDbPerSecond : 0;
    if (growSeconds > 0) gain.gain.exponentialRampToValueAtTime(dbToGain(spec.maxDb), t + RING_FADE_IN_SECONDS + growSeconds);
    osc.connect(gain).connect(this.input);
    osc.start(t);
    this.ring = { osc, gain };
  }

  /** Lets the ring die away (the feedback loop is broken). */
  stopRing(releaseSeconds = 0.25): void {
    const ring = this.ring;
    if (!ring || !this.ctx) return;
    this.ring = null;
    const t = this.ctx.currentTime;
    // Hold the current value (cancelAndHoldAtTime is missing in Firefox), then fade from there.
    const now = ring.gain.gain.value;
    ring.gain.gain.cancelScheduledValues(t);
    ring.gain.gain.setValueAtTime(now, t);
    ring.gain.gain.setTargetAtTime(0, t, Math.max(0.005, releaseSeconds / 3));
    ring.osc.onended = () => {
      ring.osc.disconnect();
      ring.gain.disconnect();
    };
    ring.osc.stop(t + releaseSeconds * 3);
  }

  get isRinging(): boolean {
    return this.ring !== null;
  }

  private ring: { osc: OscillatorNode; gain: GainNode } | null = null;

  async dispose(): Promise<void> {
    this.stop();
    await this.ctx?.close();
    this.ctx = null;
    this.preparing = null;
    this.analysers = null;
  }

  private async build(): Promise<void> {
    const ctx = this.createContext();
    const limiter = await createLimiter(ctx);
    this.limiterKind = limiter.kind;

    this.input = ctx.createGain();
    this.gainA = ctx.createGain();
    this.gainB = ctx.createGain();
    this.master = ctx.createGain();
    this.gainA.gain.value = this.pathGain('a');
    this.gainB.gain.value = this.pathGain('b');
    this.master.gain.value = dbToGain(this.outputDb);

    this.analysers = {
      a: createAnalyser(ctx, ANALYSER_FFT_SIZE),
      b: createAnalyser(ctx, ANALYSER_FFT_SIZE),
      output: createAnalyser(ctx, METER_FFT_SIZE),
    };

    // Published before rebuildChain, which needs the context.
    this.ctx = ctx;
    this.rebuildChain(this.chainSpecs);
    this.gainA.connect(this.master);
    this.gainB.connect(this.master);
    this.master.connect(limiter.node);
    limiter.node.connect(ctx.destination);
    limiter.node.connect(this.analysers.output);

    // A clip chosen before the graph existed: load it now, but a failure must not break the graph.
    // setSource() retries the load, and play() reports a clip that is still missing.
    if (this.sourceSpec.kind === 'clip' && this.sourceSpec.url) {
      await this.loadClip(ctx, this.sourceSpec.url).catch(() => undefined);
    }
  }

  private rebuildChain(chain: ProcessorSpec[]): void {
    const ctx = this.requireContext();
    const analysers = this.analysers!;
    this.input.disconnect();
    this.chain.flat().forEach((node) => node.disconnect());

    this.chain = chain.map((spec) => {
      const nodes = Array.from({ length: stageCount(spec.kind) }, () => ctx.createBiquadFilter());
      applyParams(nodes, spec, setNow);
      return nodes;
    });

    this.input.connect(this.gainA);
    this.input.connect(analysers.a);
    let previous: AudioNode = this.input;
    for (const node of this.chain.flat()) {
      previous.connect(node);
      previous = node;
    }
    previous.connect(this.gainB);
    previous.connect(analysers.b);
  }


  /**
   * Glides a parameter while audio runs (no clicks). While the context is suspended its clock stands
   * still and a glide would never arrive, so the value is set at once: the curve drawn from
   * getFrequencyResponse() then matches what the user just set, even before the first Play.
   */
  private glide(param: AudioParam, value: number): void {
    const ctx = this.requireContext();
    if (ctx.state === 'running') {
      param.setTargetAtTime(value, ctx.currentTime, TIME_CONSTANT);
    } else {
      param.cancelScheduledValues(0);
      param.value = value;
    }
  }

  /** Starts a new voice for the current source and fades it in. */
  private attack(): Voice {
    const ctx = this.requireContext();
    const t = ctx.currentTime;
    const gain = ctx.createGain();
    gain.gain.value = 0;
    gain.gain.setValueAtTime(0, t);

    const spec = this.sourceSpec;
    let node: AudioScheduledSourceNode;
    let frequency: AudioParam | null = null;
    let level = 1;
    if (spec.kind === 'sine') {
      const osc = ctx.createOscillator();
      osc.frequency.value = spec.frequencyHz;
      frequency = osc.frequency;
      node = osc;
      level = dbToGain(SINE_LEVEL_DB);
    } else {
      const src = ctx.createBufferSource();
      src.buffer = spec.kind === 'clip' ? this.loadedClip(spec.url!) : this.pinkNoiseBuffer(ctx);
      src.loop = true;
      node = src;
      level = spec.kind === 'clip' ? dbToGain(spec.gainDb ?? 0) : 1;
    }

    node.connect(gain).connect(this.input);
    node.start(t);
    gain.gain.setTargetAtTime(level, t, TIME_CONSTANT);
    return { node, gain, frequency };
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

  /** Fetches and decodes a clip once; a failed load is forgotten so it can be retried. */
  private loadClip(ctx: AudioContext, url: string): Promise<AudioBuffer> {
    let load = this.clipLoads.get(url);
    if (!load) {
      load = this.loadArrayBuffer(url)
        .then((data) => ctx.decodeAudioData(data))
        .then((buffer) => {
          this.clips.set(url, buffer);
          return buffer;
        });
      load.catch(() => this.clipLoads.delete(url));
      this.clipLoads.set(url, load);
    }
    return load;
  }

  /**
   * Decoded audio is large (a stereo minute at 48 kHz is about 23 MB), so only the clip in use is
   * kept. A voice still fading out holds its own reference to its buffer.
   */
  private forgetClipsExcept(url: string): void {
    for (const key of [...this.clipLoads.keys()]) {
      if (key === url) continue;
      this.clipLoads.delete(key);
      this.clips.delete(key);
    }
  }

  private loadedClip(url: string): AudioBuffer {
    const buffer = this.clips.get(url);
    if (!buffer) throw new Error(`Clip ${url} is not loaded yet.`);
    return buffer;
  }

  private requireContext(): AudioContext {
    if (!this.ctx) throw new Error('Audio is not started. Call start() from a user gesture first.');
    return this.ctx;
  }
}

/** At {@link GRAPH_SAMPLE_RATE}; a browser that refuses a fixed rate gets the device rate instead. */
function createAudioContext(): AudioContext {
  try {
    return new AudioContext({ latencyHint: 'interactive', sampleRate: GRAPH_SAMPLE_RATE });
  } catch (error) {
    console.warn(`Headroom: no AudioContext at ${GRAPH_SAMPLE_RATE} Hz, using the device rate.`, error);
    return new AudioContext({ latencyHint: 'interactive' });
  }
}

async function fetchArrayBuffer(url: string): Promise<ArrayBuffer> {
  const response = await fetch(url);
  if (!response.ok) throw new Error(`Could not load ${url}: HTTP ${response.status}`);
  return response.arrayBuffer();
}

function createAnalyser(ctx: AudioContext, fftSize: number): AnalyserNode {
  const analyser = ctx.createAnalyser();
  analyser.fftSize = fftSize;
  analyser.smoothingTimeConstant = 0.7;
  return analyser;
}

/**
 * Master safety stage (ADR-0008): the look-ahead brick-wall limiter in an AudioWorklet.
 * If worklets are unavailable (old browser, insecure context) a fast compressor stands in.
 */
async function createLimiter(ctx: AudioContext): Promise<{ node: AudioNode; kind: LimiterKind }> {
  if (ctx.audioWorklet && typeof AudioWorkletNode !== 'undefined') {
    try {
      await ctx.audioWorklet.addModule(limiterModuleUrl());
      const node = new AudioWorkletNode(ctx, LIMITER_PROCESSOR_NAME, {
        numberOfInputs: 1,
        numberOfOutputs: 1,
        outputChannelCount: [2],
        channelCount: 2,
        channelCountMode: 'explicit',
        channelInterpretation: 'speakers',
      });
      return { node, kind: 'brick-wall' };
    } catch (error) {
      console.warn('Headroom: brick-wall limiter unavailable, using the fallback compressor.', error);
    }
  }
  return { node: createFallbackLimiter(ctx), kind: 'fallback' };
}

/** The worklet is emitted next to this bundle. A variable keeps Vite from rewriting the URL at build time. */
function limiterModuleUrl(): string {
  const file = LIMITER_MODULE_FILE;
  return new URL(file, import.meta.url).href;
}

function createFallbackLimiter(ctx: AudioContext): DynamicsCompressorNode {
  const limiter = ctx.createDynamicsCompressor();
  limiter.threshold.value = -3;
  limiter.knee.value = 0;
  limiter.ratio.value = 20;
  limiter.attack.value = 0.001;
  limiter.release.value = 0.1;
  return limiter;
}

/** Filter nodes a processor needs: two for the 24 dB/oct high-pass, one otherwise. */
export function stageCount(kind: FilterKind): number {
  return kind === 'highpass24' ? 2 : 1;
}

/**
 * Sets a processor's nodes from its spec. Web Audio takes a high-pass's Q in dB (resonance), not as
 * the linear Q the cookbook and .NET use, so it is converted here.
 */
export function applyParams(nodes: BiquadFilterNode[], spec: ProcessorSpec, set: (param: AudioParam, value: number) => void): void {
  nodes.forEach((node, stage) => {
    const kind = spec.kind;
    const highPass = kind === 'highpass' || kind === 'highpass24';
    node.type = kind === 'highpass24' ? 'highpass' : kind;
    set(node.frequency, spec.frequencyHz);
    set(node.gain, highPass ? 0 : spec.gainDb);
    const q = spec.kind === 'highpass24' ? (BUTTERWORTH4_QS[stage] ?? 0.7071) : spec.q;
    set(node.Q, highPass ? 20 * Math.log10(q) : q);
  });
}

function setNow(param: AudioParam, value: number): void {
  param.value = value;
}
