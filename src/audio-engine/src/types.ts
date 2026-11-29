// Wire types shared with Headroom.Core.Audio (C#). Field names follow
// System.Text.Json web defaults (camelCase); enum values are set explicitly there.

export type FilterKind = 'peaking' | 'lowshelf' | 'highshelf';

export interface ProcessorSpec {
  kind: FilterKind;
  frequencyHz: number;
  gainDb: number;
  /** Only used by peaking filters. */
  q: number;
}

export type SourceKind = 'pink' | 'sine';

export interface SourceSpec {
  kind: SourceKind;
  /** Used by sine sources. */
  frequencyHz: number;
}

export type MonitorPath = 'a' | 'b';
