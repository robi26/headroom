# Architecture Decision Records

We record every significant decision as an ADR. Format is a light [MADR](https://adr.github.io/madr/) variant, see [template.md](template.md).

## Rules

- One decision per file: `NNNN-short-title.md`, numbered in order, never renumbered.
- Status is one of `Proposed`, `Accepted`, `Rejected`, `Deprecated`, `Superseded by NNNN`.
- Accepted ADRs are not rewritten. To change a decision, write a new ADR and mark the old one `Superseded by NNNN`.
- Code that implements a decision may link to it (`// see ADR-0003`).

## Index

| #    | Title                                                         | Status   |
|------|---------------------------------------------------------------|----------|
| 0001 | [Record architecture decisions](0001-record-architecture-decisions.md) | Accepted |
| 0002 | [Blazor WebAssembly UI with a TypeScript audio engine](0002-blazor-wasm-with-typescript-audio-engine.md) | Accepted |
| 0003 | [Audio engine boundary and processing chain](0003-audio-engine-boundary.md) | Accepted, amended by 0011, 0013 |
| 0004 | [Local-first storage, sync later](0004-local-first-storage.md) | Accepted |
| 0005 | [Custom design system for the UI](0005-ui-design-system.md) | Accepted |
| 0006 | [Audio material and licensing](0006-audio-material-and-licensing.md) | Accepted |
| 0007 | [Exercise model and scoring](0007-exercise-model-and-scoring.md) | Accepted, amended by 0012, 0013 |
| 0008 | [Listening safety and loudness matching](0008-listening-safety-and-loudness-matching.md) | Accepted, amended by 0011, 0012 |
| 0009 | [Two equal modes: Explore and Train](0009-explore-and-train-modes.md) | Accepted |
| 0010 | [Visualizations and interactive controls](0010-visualizations-and-interactive-controls.md) | Accepted, amended by 0011 |
| 0011 | [Analyzer and engine refinements from building M1](0011-analyzer-and-engine-refinements.md) | Accepted |
| 0012 | [EQ correction exercise](0012-eq-correction-exercise.md) | Accepted |
| 0013 | [Front-of-house focus: ring out and high-pass exercises](0013-foh-focus-ring-out-and-high-pass.md) | Accepted |
| 0014 | [Localisation: English and German](0014-localization.md) | Accepted |
| 0015 | [Installed app, updates, keeping the data, and standing accessibility and phone checks](0015-installed-app-and-standing-checks.md) | Proposed |
| 0016 | [Hosting: static files on the existing cPanel host](0016-hosting.md) | Proposed |
