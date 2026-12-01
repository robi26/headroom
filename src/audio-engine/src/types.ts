// Wire types shared with Headroom.Core.Audio (C#). Field names follow
// System.Text.Json web defaults (camelCase); enum values are set explicitly there.

/** highpass: console HPF, 12 dB/oct; highpass24: 24 dB/oct (two Butterworth stages). */
export type FilterKind = 'peaking' | 'lowshelf' | 'highshelf' | 'highpass' | 'highpass24';

export interface ProcessorSpec {
  kind: FilterKind;
  frequencyHz: number;
  gainDb: number;
  /** Used by peaking filters and the 12 dB/oct high-pass (linear Q, e.g. 0.71). */
  q: number;
}

/** A feedback-like ring (ADR-0013): a sine that fades in after a delay and grows until stopped. */
export interface RingSpec {
  frequencyHz: number;
  /** Seconds after the call before the ring starts. */
  delaySeconds: number;
  /** Level when it starts, in dBFS. */
  startDb: number;
  growDbPerSecond: number;
  /** It stops growing here. */
  maxDb: number;
}

export type SourceKind = 'pink' | 'sine' | 'clip';

export interface SourceSpec {
  kind: SourceKind;
  /** Used by sine sources. */
  frequencyHz: number;
  /** Used by clip sources: URL of an audio file to loop. */
  url?: string | null;
  /** Level correction for clips, in dB. */
  gainDb?: number;
}

export type MonitorPath = 'a' | 'b';

/** Colour of a marker, from the feedback tokens. */
export type MarkerTone = 'good' | 'near' | 'bad' | 'text';

/** A labelled vertical line at one frequency, e.g. "Answer · 2 kHz" on a result. */
export interface PlotMarker {
  frequencyHz: number;
  label: string;
  tone: MarkerTone;
  /** Dashed line, e.g. for the user's answer next to the solid correct one. */
  dashed?: boolean;
}

/** Display and interaction options for the analyzer plot (ADR-0010). */
export interface PlotOptions {
  /** Band nodes can be dragged; the plot then owns the chain of path B. */
  editable: boolean;
  showCurve: boolean;
  showA: boolean;
  showB: boolean;
  /** Width of the analyzer bands in octaves, e.g. 1/6. */
  smoothingOctaves: number;
  peakHold: boolean;
  /** Each band's own curve as a coloured area, under the summed curve. */
  showBands?: boolean;
  /** Labelled frequency lines drawn over everything else. */
  markers?: PlotMarker[] | null;
  /**
   * Bands at the start of path B's chain that the user can't see or edit, e.g. the hidden EQ of a
   * correction exercise. With a prefix, curves are computed from the band settings, not read from
   * the chain, so the prefix never shows unless {@link showPrefix} is set.
   */
  prefix?: ProcessorSpec[] | null;
  /** Draw the prefix's curve and what is left after the user's bands (prefix + bands). */
  showPrefix?: boolean;
  /** Dragging and arrow keys don't change gain (the level presets it). */
  lockGain?: boolean;
  /** Wheel and Page Up/Down don't change Q. */
  lockQ?: boolean;
  /** Draw curves from the band settings rather than the chain (the chain may hold something else). Implied by prefix and reference. */
  fromSettings?: boolean;
  /** A target to compare with, drawn dashed in the reference colour (e.g. a hidden high-pass on reveal). Not in the chain. */
  reference?: ProcessorSpec[] | null;
}

export type LimiterKind = 'brick-wall' | 'fallback';

export interface EngineStatus {
  limiter: LimiterKind;
  sampleRate: number;
  state: AudioContextState | 'not-started';
}
