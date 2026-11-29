import { beforeEach, describe, expect, it } from 'vitest';
import { AudioEngine, RELEASE_SECONDS, TIME_CONSTANT } from './engine';
import { dbToGain } from './decibels';
import { FakeAudioContext, type ParamEvent } from './testing/fakeAudioContext';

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
    engine = new AudioEngine(() => ctx as unknown as AudioContext);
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
