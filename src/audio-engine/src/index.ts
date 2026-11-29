import { AudioEngine } from './engine';

export { AudioEngine } from './engine';
export type { FilterKind, MonitorPath, ProcessorSpec, SourceKind, SourceSpec } from './types';

/** Entry point for Blazor: `module.invokeAsync("createEngine")` returns an object reference. */
export function createEngine(): AudioEngine {
  return new AudioEngine();
}
