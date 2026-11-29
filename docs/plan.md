# Headroom: project plan

Headroom is a web app for learning and testing audio technician skills. It has two equal modes (ADR-0009):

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

### M2: First exercises
- **Frequency recognition** and **EQ boost/cut identification** with octave bands; sessions and results in IndexedDB (ADR-0004, ADR-0007).
- Result reveal with visuals, "Open in Explore" bridge.
- Bundled clips with manifest and credits page (ADR-0006).

### M3: A/B, EQ matching, own tracks
- **A/B** exercise with loudness matching; **EQ matching** with curve-difference scoring.
- Difficulty ladder and level promotion.
- Import user tracks (usable in Explore and Train), loop region, band coverage detection.
- Spectrogram in Explore.

### M4: Progress and polish
- Stats: accuracy per band, history, weak spots linked to guided experiments.
- Export/import of progress, persistent storage request.
- PWA offline install, accessibility pass, mobile layout.

### Later
- Compressors: Explore first (transfer curve, gain reduction meter, envelope scope), then exercises. Needs an ADR: custom AudioWorklet compressor vs DynamicsCompressorNode.
- Sync and accounts (new ADR: ASP.NET Core API + database, auth).
- More processors: gate, saturation, reverb.

## Open questions

- **Hosting** for the static app: Azure Static Web Apps, cPanel hosting, or self-hosted (needs an ADR before the first public deploy).
- **Target devices**: is phone use a first-class goal (layout and touch controls from M1), or desktop first?
- **Languages**: English only, or English + German from the start (affects string handling from M0)?
- **Audience**: self-learners only, or should teachers be able to give tests to a class later? (affects the sync ADR)
