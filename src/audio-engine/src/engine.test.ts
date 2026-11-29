import { beforeEach, describe, expect, it } from 'vitest';
import { AudioEngine, RELEASE_SECONDS } from './engine';
import { dbToGain } from './decibels';
import { FakeAudioContext } from './testing/fakeAudioContext';

describe('AudioEngine playback lifecycle', () => {
  let ctx: FakeAudioContext;
  let engine: AudioEngine;

  beforeEach(async () => {
    ctx = new FakeAudioContext();
    engine = new AudioEngine(() => ctx as unknown as AudioContext);
    await engine.start();
  });

  it('fades a new voice in from silence', () => {
    ctx.currentTime = 1;
    engine.play();

    const [voice] = ctx.running;
    expect(voice?.startedAt).toBe(1);
    expect(voice?.voiceGain.gain.events[0]).toEqual({ kind: 'set', value: 0, time: 1 });
    expect(voice?.voiceGain.gain.finalValue).toBe(1);
  });

  it('fades out on stop and only stops the source once it is silent', () => {
    engine.play();
    const voice = ctx.sources[0]!;

    ctx.currentTime = 2;
    engine.stop();

    expect(voice.voiceGain.gain.finalValue).toBe(0);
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
    expect(second).not.toBe(first);
    expect(first.voiceGain).not.toBe(second.voiceGain);
    expect(first.voiceGain.gain.finalValue).toBe(0);
    expect(first.stoppedAt).toBe(1 + RELEASE_SECONDS);
    expect(second.voiceGain.gain.finalValue).toBe(1);
    expect(ctx.running).toEqual([second]);
  });

  it('crossfades when the source changes during playback', () => {
    engine.play();
    const pink = ctx.sources[0]!;

    ctx.currentTime = 3;
    engine.setSource({ kind: 'sine', frequencyHz: 1000 });

    const sine = ctx.sources[1]!;
    expect(pink.voiceGain.gain.finalValue).toBe(0);
    expect(pink.stoppedAt).toBe(3 + RELEASE_SECONDS);
    expect(sine.startedAt).toBe(3);
    expect(sine.voiceGain.gain.events[0]).toEqual({ kind: 'set', value: 0, time: 3 });
    expect(sine.voiceGain.gain.finalValue).toBeCloseTo(dbToGain(-15), 10);
  });

  it('does not start anything when the source changes while stopped', () => {
    engine.setSource({ kind: 'sine', frequencyHz: 440 });
    expect(ctx.sources).toHaveLength(0);
  });

  it('ends silent when stopped in the same tick it started', () => {
    engine.play();
    engine.stop();
    expect(ctx.sources[0]!.voiceGain.gain.finalValue).toBe(0);
  });
});
