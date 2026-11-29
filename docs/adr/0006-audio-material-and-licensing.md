# 0006. Audio material and licensing

- Status: Accepted
- Date: 2026-11-29

## Context

Exercises need three kinds of source: generated test signals, bundled music clips and the user's own tracks. Each has different quality and legal constraints.

## Decision

1. **Generated signals** (sine, pink noise, white noise, later sweeps), created at runtime. No licensing, no download size, available offline immediately. Pink noise is the default for beginner EQ exercises because its energy is even per octave.
2. **Bundled clips**: a small curated set (drums, bass, vocals, full mix, acoustic) of 20–40 s loops.
   - Only material whose licence allows redistribution in an app (CC0 preferred, CC-BY with attribution acceptable). Every clip is listed in `assets/audio/manifest.json` with source URL, author, licence and a content note (which bands it covers well).
   - Delivered as high-bitrate Opus or AAC (lossless masters kept outside the deployed bundle), loaded on demand and cached by the service worker.
   - Clips need full-range content; a clip without real low end is useless for 63 Hz questions. The manifest records the usable band range, and the exercise generator only asks about bands the clip covers.
3. **User's own tracks**: loaded from a local file and decoded in the browser (`decodeAudioData`), stored per ADR-0004, never uploaded. The user picks a loop region. The usable band range is estimated from the spectrum on import.

## Consequences

- Need a licence check step for each bundled clip before it is committed.
- An "About / credits" page shows the attributions from the manifest.
- Exercise generation depends on the source's band coverage (ADR-0007).
