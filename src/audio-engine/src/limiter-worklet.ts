// AudioWorklet entry point for the master limiter. Built as its own file (js/limiter-worklet.js)
// and loaded with audioWorklet.addModule() by the engine.
import { DEFAULT_LIMITER, LIMITER_PROCESSOR, PeakLimiter } from './limiterDsp';

// Globals of the AudioWorkletGlobalScope (not part of the DOM lib).
declare const sampleRate: number;
declare class AudioWorkletProcessor {
  readonly port: MessagePort;
}
declare function registerProcessor(name: string, processor: new () => AudioWorkletProcessor): void;

class LimiterProcessor extends AudioWorkletProcessor {
  private readonly limiter = new PeakLimiter(sampleRate, DEFAULT_LIMITER, 2);

  process(inputs: Float32Array[][], outputs: Float32Array[][]): boolean {
    const output = outputs[0];
    if (output) this.limiter.process(inputs[0] ?? [], output);
    return true;
  }
}

registerProcessor(LIMITER_PROCESSOR, LimiterProcessor);
