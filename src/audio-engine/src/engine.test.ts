import { beforeEach, describe, expect, it } from 'vitest';
import {
  AudioEngine,
  DEFAULT_OUTPUT_DB,
  FREQUENCY_TIME_CONSTANT,
  GRAPH_SAMPLE_RATE,
  LIMITER_PROCESSOR_NAME,
  RELEASE_SECONDS,
  TIME_CONSTANT,
} from './engine';
import { LIMITER_PROCESSOR } from './limiterDsp';
import loudnessMatchCs from '../../Headroom.Core/Audio/LoudnessMatch.cs?raw';
import { dbToGain } from './decibels';
import { FakeAudioBuffer, FakeAudioContext, FakeBufferSource, type ParamEvent } from './testing/fakeAudioContext';

// Expected voice-gain automation. A fade is always setTargetAtTime with the engine's time
// constant; an immediate jump (setValueAtTime to a non-zero level) or a cancellation would
// make these sequences differ, so the tests assert the complete list.
const silentAt = (time: number): ParamEvent => ({ kind: 'set', value: 0, time });
const fadeTo = (value: number, time: number): ParamEvent => ({ kind: 'target', value, time, timeConstant: TIME_CONSTANT });

describe('AudioEngine playback lifecycle', () => {
  let ctx: FakeAudioContext;
  let engine: AudioEngine;

  beforeEach(async () => {
    ctx = new FakeAudioContext();
    engine = new AudioEngine({ createContext: () => ctx as unknown as AudioContext });
    await engine.start();
  });

  it('fades a new voice in from silence', () => {
    ctx.currentTime = 1;
    engine.play();

    const voice = ctx.sources[0]!;
    expect(voice.startedAt).toBe(1);
    expect(voice.voiceGain.gain.value).toBe(0);
    expect(voice.voiceGain.gain.events).toEqual([silentAt(1), fadeTo(1, 1)]);
  });

  it('fades out on stop and only stops the source once it is silent', () => {
    engine.play();
    const voice = ctx.sources[0]!;

    ctx.currentTime = 2;
    engine.stop();

    expect(voice.voiceGain.gain.events).toEqual([silentAt(0), fadeTo(1, 0), fadeTo(0, 2)]);
    expect(voice.stoppedAt).toBe(2 + RELEASE_SECONDS);
    expect(engine.isPlaying).toBe(false);
  });

  it('does not revive the outgoing voice when play follows stop quickly', () => {
    engine.play();
    const first = ctx.sources[0]!;

    ctx.currentTime = 1;
    engine.stop();
    ctx.currentTime = 1.01; // still inside the release
    engine.play();

    const second = ctx.sources[1]!;
    expect(first.voiceGain).not.toBe(second.voiceGain);
    expect(first.voiceGain.gain.events).toEqual([silentAt(0), fadeTo(1, 0), fadeTo(0, 1)]);
    expect(first.stoppedAt).toBe(1 + RELEASE_SECONDS);
    expect(second.voiceGain.gain.events).toEqual([silentAt(1.01), fadeTo(1, 1.01)]);
    expect(ctx.running).toEqual([second]);
  });

  it('crossfades when the source changes during playback', () => {
    engine.play();
    const pink = ctx.sources[0]!;

    ctx.currentTime = 3;
    engine.setSource({ kind: 'sine', frequencyHz: 1000 });

    const sine = ctx.sources[1]!;
    expect(pink.voiceGain.gain.events).toEqual([silentAt(0), fadeTo(1, 0), fadeTo(0, 3)]);
    expect(pink.stoppedAt).toBe(3 + RELEASE_SECONDS);
    expect(sine.startedAt).toBe(3);
    expect(sine.voiceGain.gain.events).toEqual([silentAt(3), fadeTo(dbToGain(-15), 3)]);
  });

  it('does not start anything when the source changes while stopped', () => {
    engine.setSource({ kind: 'sine', frequencyHz: 440 });
    expect(ctx.sources).toHaveLength(0);
  });

  it('stays silent when stopped in the same tick it started', () => {
    // Regression: cancelScheduledValues here would drop the initial setValueAtTime(0)
    // and let the gain jump to its default of 1 before fading.
    engine.play();
    engine.stop();

    const events = ctx.sources[0]!.voiceGain.gain.events;
    expect(events).toEqual([silentAt(0), fadeTo(1, 0), fadeTo(0, 0)]);
    expect(events.some((e) => e.kind === 'cancel')).toBe(false);
  });

  it('never cancels voice automation', () => {
    engine.play();
    ctx.currentTime = 0.5;
    engine.setSource({ kind: 'sine', frequencyHz: 1000 });
    ctx.currentTime = 0.51;
    engine.stop();
    engine.play();

    for (const source of ctx.sources) {
      expect(source.voiceGain.gain.events.filter((e) => e.kind === 'cancel')).toEqual([]);
    }
  });
});

describe('AudioEngine graph and controls', () => {
  let ctx: FakeAudioContext;
  let engine: AudioEngine;
  const loads: string[] = [];

  beforeEach(() => {
    ctx = new FakeAudioContext();
    loads.length = 0;
    engine = new AudioEngine({
      createContext: () => ctx as unknown as AudioContext,
      loadArrayBuffer: async (url) => {
        loads.push(url);
        return new ArrayBuffer(8);
      },
    });
  });

  it('uses the same processor name as the limiter worklet', () => {
    expect(LIMITER_PROCESSOR_NAME).toBe(LIMITER_PROCESSOR);
  });

  it('prepares the graph without resuming, and only once', async () => {
    let created = 0;
    engine = new AudioEngine({ createContext: () => (created++, ctx as unknown as AudioContext) });
    await Promise.all([engine.prepare(), engine.prepare()]);
    expect(created).toBe(1);
    expect(ctx.resumeCalls).toBe(0);
    expect(engine.getAnalysers()).not.toBeNull();

    await engine.start();
    expect(ctx.resumeCalls).toBe(1);
    expect(created).toBe(1);
  });

  it('falls back to the compressor limiter when worklets are unavailable', async () => {
    await engine.prepare();
    expect(engine.getStatus().limiter).toBe('fallback');
  });

  it('keeps a chain and monitor set before preparing, and builds them later', async () => {
    engine.setChain([{ kind: 'peaking', frequencyHz: 1000, gainDb: 6, q: 1.41 }]);
    engine.setMonitor('b');
    await engine.prepare();

    expect(ctx.biquads).toHaveLength(1);
    expect(ctx.biquads[0]!.gain.value).toBe(6);
    expect(engine.getChain()).toEqual([{ kind: 'peaking', frequencyHz: 1000, gainDb: 6, q: 1.41 }]);
  });

  it('sums the band responses of the real filter nodes', async () => {
    await engine.prepare();
    engine.setChain([
      { kind: 'peaking', frequencyHz: 500, gainDb: 6, q: 1 },
      { kind: 'highshelf', frequencyHz: 8000, gainDb: -2, q: 0.7 },
    ]);
    const out = new Float32Array(3);
    expect(engine.getChainResponse(new Float32Array([100, 1000, 10000]), out)).toBe(true);
    expect(Array.from(out).map((v) => Math.round(v * 10) / 10)).toEqual([4, 4, 4]);
  });

  it('computes the response of bands outside the chain without touching the chain', async () => {
    await engine.prepare();
    engine.setChain([{ kind: 'peaking', frequencyHz: 1000, gainDb: -3, q: 1 }]);
    const out = new Float32Array(2);

    const ok = engine.getSpecResponse(
      [
        { kind: 'peaking', frequencyHz: 500, gainDb: 6, q: 1 },
        { kind: 'lowshelf', frequencyHz: 100, gainDb: 2, q: 0.7 },
      ],
      new Float32Array([100, 1000]),
      out,
    );

    expect(ok).toBe(true);
    expect(Array.from(out).map((v) => Math.round(v * 10) / 10)).toEqual([8, 8]);
    expect(engine.getChain()).toEqual([{ kind: 'peaking', frequencyHz: 1000, gainDb: -3, q: 1 }]);
    expect(ctx.biquads.filter((b) => b.connections.length > 0)).toHaveLength(1);
  });

  it('builds a 24 dB/oct high-pass from two Butterworth stages with Q in dB', async () => {
    await engine.prepare();
    engine.setChain([
      { kind: 'highpass24', frequencyHz: 120, gainDb: 0, q: 0.71 },
      { kind: 'highpass', frequencyHz: 80, gainDb: 5, q: 0.7071 },
    ]);

    expect(ctx.biquads.map((b) => b.type)).toEqual(['highpass', 'highpass', 'highpass']);
    expect(ctx.biquads.map((b) => Math.round(b.Q.value * 100) / 100)).toEqual([
      Math.round(20 * Math.log10(0.5412) * 100) / 100,
      Math.round(20 * Math.log10(1.3066) * 100) / 100,
      Math.round(20 * Math.log10(0.7071) * 100) / 100,
    ]);
    expect(ctx.biquads.map((b) => b.frequency.value)).toEqual([120, 120, 80]);
    expect(ctx.biquads[2]!.gain.value).toBe(0);
  });

  it('glides the output level and clamps it', async () => {
    await engine.start();
    engine.setOutputLevel(-12);
    engine.setOutputLevel(+20);
    const master = ctx.gains.find((g) => g.gain.events.some((e) => e.kind === 'target' && e.value === Math.pow(10, -12 / 20)));
    expect(master).toBeDefined();
    expect(master!.gain.events.at(-1)).toMatchObject({ kind: 'target', value: 1 });
    expect(DEFAULT_OUTPUT_DB).toBe(-6);
  });

  it('applies the level match to path B only, and only while B is heard', async () => {
    engine.setLevelMatch(-3);
    engine.setMonitor('b');
    await engine.prepare();
    // Built in this order: input, gainA, gainB, master.
    const [, gainA, gainB] = ctx.gains;
    expect(gainA!.gain.value).toBe(0);
    expect(gainB!.gain.value).toBeCloseTo(dbToGain(-3), 9);

    engine.setMonitor('a');
    expect(gainA!.gain.value).toBe(1);
    expect(gainB!.gain.value).toBe(0);

    engine.setLevelMatch(-100);
    engine.setMonitor('b');
    expect(gainB!.gain.value).toBeCloseTo(dbToGain(-24), 9);

    engine.setLevelMatch(0);
    expect(gainB!.gain.value).toBe(1);
  });

  it('glides a playing tone to a new frequency without a new voice', async () => {
    await engine.start();
    await engine.setSource({ kind: 'sine', frequencyHz: 440 });
    engine.play();
    ctx.currentTime = 1;
    engine.setToneFrequency(880);

    expect(ctx.sources).toHaveLength(1);
    const osc = ctx.sources[0] as unknown as { frequency: { value: number; events: ParamEvent[] } };
    expect(osc.frequency.value).toBe(440);
    expect(osc.frequency.events).toEqual([{ kind: 'target', value: 880, time: 1, timeConstant: FREQUENCY_TIME_CONSTANT }]);
  });

  it('loads and decodes a clip once, then loops it', async () => {
    await engine.start();
    await engine.setSource({ kind: 'clip', frequencyHz: 0, url: 'audio/drums.opus', gainDb: -3 });
    await engine.setSource({ kind: 'pink', frequencyHz: 0 });
    await engine.setSource({ kind: 'clip', frequencyHz: 0, url: 'audio/drums.opus', gainDb: -3 });
    engine.play();

    expect(loads).toEqual(['audio/drums.opus']);
    expect(ctx.decodeCalls).toBe(1);
    const source = ctx.sources[0] as FakeBufferSource;
    expect(source.buffer).toBeInstanceOf(FakeAudioBuffer);
    expect(source.loop).toBe(true);
    expect(source.voiceGain.gain.events.at(-1)).toMatchObject({ value: Math.pow(10, -3 / 20) });
  });

  it('keeps only the clip in use decoded', async () => {
    await engine.start();
    await engine.setSource({ kind: 'clip', frequencyHz: 0, url: 'a.opus' });
    await engine.setSource({ kind: 'clip', frequencyHz: 0, url: 'b.opus' });
    await engine.setSource({ kind: 'pink', frequencyHz: 0 });
    await engine.setSource({ kind: 'clip', frequencyHz: 0, url: 'b.opus' });
    await engine.setSource({ kind: 'clip', frequencyHz: 0, url: 'a.opus' });

    // b stays decoded across pink noise; a was dropped for b and is decoded again.
    expect(loads).toEqual(['a.opus', 'b.opus', 'a.opus']);
  });

  it('retries a clip whose load failed', async () => {
    let attempts = 0;
    engine = new AudioEngine({
      createContext: () => ctx as unknown as AudioContext,
      loadArrayBuffer: async () => {
        if (attempts++ === 0) throw new Error('offline');
        return new ArrayBuffer(8);
      },
    });
    await engine.start();
    await expect(engine.setSource({ kind: 'clip', frequencyHz: 0, url: 'a.opus' })).rejects.toThrow('offline');
    await engine.setSource({ kind: 'clip', frequencyHz: 0, url: 'a.opus' });
    expect(attempts).toBe(2);
  });

  it('applies parameter changes at once while the context is suspended, so the curve is right before Play', async () => {
    await engine.prepare();
    engine.setChain([{ kind: 'peaking', frequencyHz: 1000, gainDb: 0, q: 1.41 }]);
    engine.setChain([{ kind: 'peaking', frequencyHz: 2000, gainDb: 6, q: 1.41 }]);

    const biquad = ctx.biquads[0]!;
    expect(biquad.gain.value).toBe(6);
    expect(biquad.frequency.value).toBe(2000);
    expect(biquad.gain.events.some((e) => e.kind === 'target')).toBe(false);
  });

  it('glides parameter changes once audio runs', async () => {
    await engine.start();
    engine.setChain([{ kind: 'peaking', frequencyHz: 1000, gainDb: 0, q: 1.41 }]);
    engine.setChain([{ kind: 'peaking', frequencyHz: 1000, gainDb: 6, q: 1.41 }]);

    expect(ctx.biquads[0]!.gain.events.at(-1)).toMatchObject({ kind: 'target', value: 6 });
  });

  it('still prepares when a clip chosen beforehand cannot be loaded, and can then play pink noise', async () => {
    engine = new AudioEngine({
      createContext: () => ctx as unknown as AudioContext,
      loadArrayBuffer: async () => {
        throw new Error('offline');
      },
    });
    await engine.setSource({ kind: 'clip', frequencyHz: 0, url: 'missing.opus' });

    await engine.start();
    await engine.setSource({ kind: 'pink', frequencyHz: 0 });
    engine.play();

    expect(engine.isPlaying).toBe(true);
  });

  it('can prepare again after a failed attempt', async () => {
    let attempts = 0;
    engine = new AudioEngine({
      createContext: () => {
        if (attempts++ === 0) throw new Error('no audio device');
        return ctx as unknown as AudioContext;
      },
    });

    await expect(engine.prepare()).rejects.toThrow('no audio device');
    await engine.prepare();
    expect(engine.getAnalysers()).not.toBeNull();
  });
});

describe('graph sample rate', () => {
  it('is the rate .NET computes loudness matching at', () => {
    const match = loudnessMatchCs.match(/public const double SampleRate = (\d+);/);
    expect(Number(match?.[1])).toBe(GRAPH_SAMPLE_RATE);
  });
});

describe('feedback ring', () => {
  let ctx: FakeAudioContext;
  let engine: AudioEngine;

  beforeEach(async () => {
    ctx = new FakeAudioContext();
    engine = new AudioEngine({ createContext: () => ctx as unknown as AudioContext });
    await engine.start();
  });

  const ring = { frequencyHz: 1600, delaySeconds: 2, startDb: -30, growDbPerSecond: 2, maxDb: -10 };

  it('fades in after the delay, grows to its maximum and runs through path B', () => {
    ctx.currentTime = 1;
    engine.startRing(ring);

    const osc = ctx.sources.at(-1) as unknown as { frequency: { value: number }; startedAt: number; connections: { gain: { events: unknown[] }; connections: unknown[] }[] };
    expect(osc.frequency.value).toBe(1600);
    expect(osc.startedAt).toBe(3);
    const gain = osc.connections[0]!;
    expect(gain.gain.events).toEqual([
      { kind: 'set', value: 0, time: 3 },
      { kind: 'linear', value: dbToGain(-30), time: 3.05 },
      { kind: 'exponential', value: dbToGain(-10), time: 3.05 + 10 },
    ]);
    // Into the input node, which feeds both paths and the chain of B.
    expect(gain.connections).toHaveLength(1);
    expect(engine.isRinging).toBe(true);
  });

  it('dies away when stopped, and stops with playback', () => {
    engine.startRing(ring);
    const osc = ctx.sources.at(-1) as unknown as { stoppedAt: number | null };
    ctx.currentTime = 5;
    engine.stopRing(0.3);
    expect(osc.stoppedAt).toBeCloseTo(5.9, 9);
    expect(engine.isRinging).toBe(false);

    engine.play();
    engine.startRing(ring);
    engine.stop();
    expect(engine.isRinging).toBe(false);
  });
});
