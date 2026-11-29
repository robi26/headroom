# Design mockups

Source files of the main-screen mockups (ADR-0005), exported from the design canvas on 2026-11-29.

| File | Screen |
|---|---|
| `Main.dc.html` | Home: choose Explore or Train |
| `Explore.dc.html` | Explore: EQ playground with 1–5 bands, spectrum, guided experiment (interactive) |
| `Exercise.dc.html` | Train: EQ boost/cut question in progress, visuals hidden |
| `Result.dc.html` | Train: result reveal with A/B spectra, applied EQ and points |
| `Stats.dc.html` | Progress: accuracy per band, weak spots, levels |
| `canvas.json` | Canvas layout and titles |

These are design files, not app code. They use the canvas runtime (`support.js`) and do not render when opened directly in a browser. The live, clickable version is the canvas artifact: https://claude.ai/artifact/UjcgCmJhgtQgkLVAyATUHL (private until shared).

Design notes that carry over into the app:

- Dark studio look by default; light theme not designed yet.
- Colour pair used everywhere: blue `#6CA6E8` = A (original), amber `#F2A53A` = B (processed).
- Type: Sora for headings, Inter for text, JetBrains Mono for values (Hz, dB, Q).
- The EQ curve in `Explore.dc.html` uses the Audio EQ Cookbook biquad formulas (the same ones as Web Audio's `BiquadFilterNode`), so curves are the real response.
- All numbers on Home and Progress are example data.
