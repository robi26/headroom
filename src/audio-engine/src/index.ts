import { AudioEngine } from './engine';
import { AnalyzerPlot, type PlotListener } from './widgets/analyzerPlot';
import { LevelMeter } from './widgets/levelMeter';
import type { PlotOptions, ProcessorSpec } from './types';

export { AudioEngine } from './engine';
export type { EngineStatus, FilterKind, MarkerTone, MonitorPath, PlotMarker, PlotOptions, ProcessorSpec, SourceKind, SourceSpec } from './types';

/** Entry point for Blazor: `module.invokeAsync("createEngine")` returns an object reference. */
export function createEngine(): AudioEngine {
  return new AudioEngine();
}

/**
 * Attaches the analyzer plot to an empty element owned by a Blazor component (ADR-0010).
 * The graph is prepared first (context still suspended), so analysers and filter nodes exist.
 */
export async function attachPlot(
  engine: AudioEngine,
  host: HTMLElement,
  listener: PlotListener | null,
  options: PlotOptions,
  bands: ProcessorSpec[],
  selected: number,
): Promise<AnalyzerPlot> {
  await engine.prepare();
  return new AnalyzerPlot(engine, host, listener, options, bands, selected);
}

export async function attachMeter(engine: AudioEngine, host: HTMLElement): Promise<LevelMeter> {
  await engine.prepare();
  return new LevelMeter(engine, host);
}
