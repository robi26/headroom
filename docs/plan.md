# Headroom: project plan

Headroom is a web app for learning and testing audio technician skills, aimed at **front-of-house (FOH) live sound engineers** (ADR-0013). It has two equal modes (ADR-0009):

- **Explore**: play with every setting and see and hear what each parameter does, with live visualizations and guided experiments.
- **Train**: scored exercises and tests with a difficulty ladder and progress statistics.

It starts with frequencies and EQ; compressors come later. Decisions are recorded in [docs/adr](adr/README.md).

## Milestones

### M0: Foundation (done)
- Solution skeleton per ADR-0002 (Core, Web, audio-engine, test projects); TS build hooked into MSBuild.
- CI: build, xUnit, bUnit, Vitest.
- Visual design of the main screens (ADR-0005), design tokens, component playground page.

### M1: Audio engine and Explore EQ (done, except bundled clips)
- Engine: sources (sine, pink noise, bundled clips), A/B paths with crossfade, biquad chain, smoothed parameters (ADR-0003). Clip sources work in the engine; the clips themselves still need licensed material (ADR-0006).
- Visuals and widgets: spectrum analyzer, A/B spectrum overlay, EQ curve with draggable nodes, level meters (ADR-0010).
- Master limiter, first-run calibration and device choice (ADR-0008).
- **Explore**: parametric EQ playground with 1–5 bands (add/remove, each low shelf, bell or high shelf) and a tone generator with frequency slider; the first 3–5 guided experiments.

### M2: First exercises (done, except bundled clips)
- **Frequency recognition** (sine tone; levels: 3 bands two octaves apart, 7 octave bands, all 10) and **EQ boost/cut identification** (pink noise, one-octave bell; levels: 3 bands +12 dB, 10 bands +12 dB, ±12 dB with cuts, ±6 dB). Questions come from a seeded generator, so a session can be reproduced from its seed; bands the playback device can't reproduce are left out (ADR-0007, ADR-0008).
- Scoring per ADR-0007: 10 points for the band, 5 for a neighbour (not on the 3-band levels, where a neighbour is two octaves away), +2 for naming boost or cut. Point values live in `ScoringRules`, levels in `ExerciseCatalog`.
- Loudness matching for EQ questions (ADR-0008): path B is turned down or up by the K-weighted (BS.1770) loudness change of pink noise through the bell, computed analytically, so a boost isn't given away by level.
- Sessions and answers in IndexedDB (schema v2: `sessions`, append-only `results`, ADR-0004); a browser that refuses storage still trains, with a notice.
- Result reveal with both spectra, the applied curve and markers for the right band and the answer; "Open in Explore" loads the exact EQ or tone, with a link back to the session. Keyboard shortcuts: Space, S/A/B, 1–0, ↑/↓, Enter.
- Still open: bundled clips with manifest and credits page (ADR-0006), waiting for licensed material.

### FOH exercises (ADR-0013, started after M2)
- **Ring out**: a feedback-like ring builds up after Play; set a console notch's frequency by ear, then cut. Only committed cuts count (sweeping finds nothing), 3 cuts allowed, 4 points per missed cut; scored by time minus misses; tolerance from ±1/4 to ±1/12 octave.
- **High-pass**: match a hidden console HPF (12 or 24 dB/octave) by ear. Scored by the corner error in octaves (no points from 1/2 octave off).
- Guards: no level meter while a question is open; `ChanceLevelTests` keeps blind strategies at or below a quarter of the points.
- Train page grouped into "At the console" and "Ear basics".
- Next candidates: vocal and instrument clips (licensed, ADR-0006), two rings at once, GEQ for wedges and system tuning, delay/time alignment, vocal compression.

### M3: A/B, EQ matching, own tracks
- **A/B** exercise with loudness matching; **EQ matching** with curve-difference scoring. *Started early as EQ correction (ADR-0012):* a hidden EQ changes pink noise or an own track, the user sets an EQ that undoes it and then sees both; 5 levels from "1 bell, find the frequency" to "shelf and bell", scored by the remaining curve error relative to the hidden EQ. The matching variant can follow as a mode.
- Difficulty ladder and level promotion.
- Import user tracks (usable in Explore and Train), loop region, band coverage detection. *Started early:* the EQ playground can play the user's own files (any format the browser decodes, up to 200 MB). They are stored as the original file in IndexedDB (schema v3, `tracks`), never uploaded, and play at the pink-noise reference level (RMS corrected to −18 dBFS, at most +12 dB). Still to do: loop region, band coverage, use in Train.
- Spectrogram in Explore.

### M4: Progress and polish
- Stats (Progress page, done): points per exercise with a trend over the last 20 sessions, exact answers per octave band, ring out per frequency region with time, missed cuts and where first cuts land, high-pass distance and bias; weak spots (at least 4 answers) link to the band in Explore or a guided experiment. Period: 7 days, 30 days or all. Thresholds live in `ProgressStats` (tuning, ADR-0007).
- Persistent storage request (done): "Your data" on Progress shows whether the browser keeps the data and asks it to (ADR-0015).
- PWA (done): works offline (fonts included), "a new version is ready" notice that never reloads unasked, install button where the browser offers it (ADR-0015).
- Accessibility pass and mobile layout (done): axe-core and a 390 px phone check run on every screen in the browser tests; two-row header on phones (ADR-0015).
- Still open: export/import of progress as a JSON file (ADR-0004).

### Later
- Compressors: Explore first (transfer curve, gain reduction meter, envelope scope), then exercises. Needs an ADR: custom AudioWorklet compressor vs DynamicsCompressorNode.
- Sync and accounts (new ADR: ASP.NET Core API + database, auth).
- More processors: gate, saturation, reverb.

## Open questions

- ~~**Hosting**~~: decided 2026-12-06, the cPanel host at https://headroom.steigis.ch, deployed by GitHub Actions after CI passes on `main` (`deploy/deploy.py`, ADR-0016).
- **Target devices**: is phone use a first-class goal (layout and touch controls from M1), or desktop first?
- ~~**Languages**~~: decided 2026-12-01, English and German, more possible (ADR-0014).
- **Audience**: self-learners only, or should teachers be able to give tests to a class later? (affects the sync ADR)
