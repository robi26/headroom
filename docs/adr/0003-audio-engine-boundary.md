# 0003. Audio engine boundary and processing chain

- Status: Accepted
- Amended by: [0011](0011-analyzer-and-engine-refinements.md), [0013](0013-foh-focus-ring-out-and-high-pass.md)
- Date: 2026-11-29

## Context

Blazor (C#) and the audio engine (TS) talk through JS interop (ADR-0002). Interop calls are cheap enough for user actions, but not for per-sample work or 60 fps visuals. Exercises need seamless A/B switching, EQ curves, a live spectrum, and later compressors.

## Decision drivers

- No clicks, gaps or drift when switching A/B.
- Visuals (spectrum, EQ curve, meters) at full frame rate.
- Adding new processors (compressor, gate, saturation) later without changing the engine core.

## Decision

**Narrow command API.** C# sends high-level commands and receives events; it never touches samples or animation frames.

```ts
// sketch of the interop surface
loadSource(src: SourceSpec): Promise<SourceInfo>     // generated | bundled clip | user file
setChain(chain: ProcessorSpec[]): void               // e.g. [{ kind: "peaking", freq, gainDb, q }]
play(opts?): void; stop(): void
setMonitor(path: "A" | "B"): void                    // crossfade between dry and processed
setParam(processorId, name, value): void            // smoothed, never clicks
attachWidget(elementId, kind, opts): WidgetHandle    // visuals and interactive controls, see ADR-0010
// events back to .NET: paramChanged (throttled), paramChangeEnded, playbackEnded, levelWarning, error
```

**Parallel A/B paths.** Source → split → path A (reference) and path B (processed) → per-path gain → master (safety limiter, ADR-0008) → output. Both paths always run; switching is a 10–20 ms gain crossfade, so playback position stays identical and there are no clicks.

**Processor specs, not nodes.** The chain is described as data (`ProcessorSpec`). The engine turns specs into nodes: v1 uses `BiquadFilterNode` (peaking, low/high shelf, low/high pass). The same spec type gives `getFrequencyResponse()` for drawing curves and scoring EQ-matching (ADR-0007).

**Visuals and dragged controls in TS.** Spectrum (`AnalyserNode` per path), curves, meters and continuously dragged controls are drawn and handled by the engine inside an element the Blazor component owns, via `requestAnimationFrame`. Details in ADR-0010.

**Explore and Train share the engine.** Both modes (ADR-0009) use the same chain and processors, so what is practised in Explore sounds exactly like what is tested in Train.

## Consequences

- Compressors later become a new `ProcessorSpec` kind. The built-in `DynamicsCompressorNode` has fixed knee behaviour, no make-up gain and no documented attack/release curves, which is too vague for teaching. A follow-up ADR will likely choose a custom `AudioWorklet` compressor with exact, explainable parameters.
- Pink noise is generated once into a looping `AudioBuffer` (Paul Kellet filter); an `AudioWorklet` is only introduced when needed.
- `AudioContext` must be resumed on a user gesture (browser autoplay policy), so the first exercise starts with an explicit "Start" click.
