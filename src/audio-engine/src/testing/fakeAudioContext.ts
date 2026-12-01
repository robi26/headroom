// Minimal stand-in for the Web Audio API so engine behaviour can be tested in Node.
// It records automation events and start/stop times; it does not produce sound.

export type ParamEvent =
  | { kind: 'set'; value: number; time: number }
  | { kind: 'target'; value: number; time: number; timeConstant: number }
  | { kind: 'cancel'; time: number }
  | { kind: 'linear'; value: number; time: number }
  | { kind: 'exponential'; value: number; time: number };

export class FakeParam {
  readonly events: ParamEvent[] = [];

  constructor(public value: number) {}

  setValueAtTime(value: number, time: number): this {
    this.events.push({ kind: 'set', value, time });
    return this;
  }

  setTargetAtTime(value: number, time: number, timeConstant: number): this {
    this.events.push({ kind: 'target', value, time, timeConstant });
    return this;
  }

  linearRampToValueAtTime(value: number, time: number): this {
    this.events.push({ kind: 'linear', value, time });
    return this;
  }

  exponentialRampToValueAtTime(value: number, time: number): this {
    this.events.push({ kind: 'exponential', value, time });
    return this;
  }

  /** Recorded rather than applied, so tests can assert it is not used where it would cause a jump. */
  cancelScheduledValues(time: number): this {
    this.events.push({ kind: 'cancel', time });
    return this;
  }
}

export class FakeNode {
  connections: FakeNode[] = [];

  connect<T extends FakeNode>(node: T): T {
    this.connections.push(node);
    return node;
  }

  disconnect(): void {
    this.connections = [];
  }
}

export class FakeGain extends FakeNode {
  readonly gain = new FakeParam(1);
}

export class FakeSource extends FakeNode {
  startedAt: number | null = null;
  stoppedAt: number | null = null;
  onended: (() => void) | null = null;

  start(when = 0): void {
    this.startedAt = when;
  }

  stop(when = 0): void {
    this.stoppedAt = when;
  }

  /** The gain node this source feeds directly: its voice gain. */
  get voiceGain(): FakeGain {
    const gain = this.connections[0];
    if (!(gain instanceof FakeGain)) throw new Error('Source is not connected to a gain node.');
    return gain;
  }
}

export class FakeOscillator extends FakeSource {
  readonly frequency = new FakeParam(440);
}

export class FakeBufferSource extends FakeSource {
  buffer: unknown = null;
  loop = false;
}

export class FakeBiquad extends FakeNode {
  type = 'peaking';
  readonly frequency = new FakeParam(350);
  readonly gain = new FakeParam(0);
  readonly Q = new FakeParam(1);

  /** Flat response at the current gain, enough to check how the engine combines bands. */
  getFrequencyResponse(frequencies: Float32Array, magnitude: Float32Array, _phase: Float32Array): void {
    for (let i = 0; i < frequencies.length; i++) magnitude[i] = Math.pow(10, this.gain.value / 20);
  }
}

export class FakeAnalyser extends FakeNode {
  fftSize = 2048;
  smoothingTimeConstant = 0.8;
}

export class FakeAudioBuffer {
  constructor(readonly source: ArrayBuffer) {}
}

export class FakeCompressor extends FakeNode {
  readonly threshold = new FakeParam(-24);
  readonly knee = new FakeParam(30);
  readonly ratio = new FakeParam(12);
  readonly attack = new FakeParam(0.003);
  readonly release = new FakeParam(0.25);
}

export class FakeAudioContext {
  currentTime = 0;
  readonly sampleRate = 48000;
  readonly destination = new FakeNode();
  readonly sources: FakeSource[] = [];
  readonly gains: FakeGain[] = [];

  createGain(): FakeGain {
    const gain = new FakeGain();
    this.gains.push(gain);
    return gain;
  }

  createOscillator(): FakeOscillator {
    const osc = new FakeOscillator();
    this.sources.push(osc);
    return osc;
  }

  createBufferSource(): FakeBufferSource {
    const src = new FakeBufferSource();
    this.sources.push(src);
    return src;
  }

  createBiquadFilter(): FakeBiquad {
    const biquad = new FakeBiquad();
    this.biquads.push(biquad);
    return biquad;
  }

  createDynamicsCompressor(): FakeCompressor {
    return new FakeCompressor();
  }

  readonly analysers: FakeAnalyser[] = [];

  createAnalyser(): FakeAnalyser {
    const analyser = new FakeAnalyser();
    this.analysers.push(analyser);
    return analyser;
  }

  readonly biquads: FakeBiquad[] = [];
  decodeCalls = 0;

  decodeAudioData(data: ArrayBuffer): Promise<FakeAudioBuffer> {
    this.decodeCalls++;
    return Promise.resolve(new FakeAudioBuffer(data));
  }

  createBuffer(_channels: number, length: number, sampleRate: number) {
    const data = new Float32Array(length);
    return { sampleRate, getChannelData: () => data };
  }

  state: 'suspended' | 'running' | 'closed' = 'suspended';
  resumeCalls = 0;

  resume(): Promise<void> {
    this.resumeCalls++;
    this.state = 'running';
    return Promise.resolve();
  }

  close(): Promise<void> {
    return Promise.resolve();
  }

  /** Sources that are started and not scheduled to stop. */
  get running(): FakeSource[] {
    return this.sources.filter((s) => s.startedAt !== null && s.stoppedAt === null);
  }
}
