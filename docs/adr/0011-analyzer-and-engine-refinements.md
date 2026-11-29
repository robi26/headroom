# 0011. Analyzer and engine refinements from building M1

- Status: Proposed
- Date: 2026-11-29
- Amends: ADR-0003, ADR-0008, ADR-0010

## Context

Building the EQ playground (M1) turned up four places where the accepted ADRs needed more detail, or where a better option appeared during implementation.

## Decision

1. **Spectrum as a fractional-octave RTA instead of a tilted FFT display** (amends ADR-0010).
   ADR-0010 proposed per-bin FFT levels with an optional +3 dB/octave tilt so pink noise reads flat. Instead, the analyzer sums the power of all FFT bins inside each fractional-octave band (1/3 to 1/24 octave, selectable), like a hardware real-time analyzer. Pink noise reads flat because of how the bands are built, so no tilt is needed. Band levels are in dBFS: the sum is corrected for the AnalyserNode's Blackman window, so a band shows the signal power it actually contains. Bands narrower than one FFT bin, at low frequencies, are integrated over fractional bins instead of dropping out.

2. **Band nodes are HTML buttons over the canvas, not SVG** (amends ADR-0010).
   Each node is a real `<button>` with `role="slider"`, an `aria-valuetext` such as "Band 2, Bell, 500 Hz, +2.0 dB, Q 1.41", and arrow-key, Page Up/Down and wheel control. That gives focus handling and screen-reader support for free. Curves, grid and spectra stay on the canvas.

3. **The audio graph is prepared before the first user gesture** (amends ADR-0003).
   `prepare()` creates the AudioContext in its suspended state and builds the whole graph, so widgets can attach analysers and read filter responses while the page loads. `start()` only resumes the context, from a click, as browser autoplay policy requires. Commands such as setChain and setMonitor are kept when given before prepare() and applied when the graph is built.

4. **The safety limiter is a look-ahead brick-wall limiter in an AudioWorklet** (implements ADR-0008).
   Ceiling −1 dBFS, look-ahead 2 ms, release 80 ms, channels linked. The per-sample target gain is minimum-held over the look-ahead and smoothed by a moving average of the same length, so the gain has already come down when a peak leaves the delay line. No sample exceeds the ceiling, and there is no hard gain step. The worklet is a separate, self-contained module (`js/limiter-worklet.js`). If worklets are unavailable, a fast compressor stands in and the engine reports `limiter: "fallback"`.

## Consequences

- The analyzer's absolute levels are meaningful (dBFS per band), which later exercises and the level meter can rely on.
- The C# interop layer must create exactly one JS engine even when page commands and widgets ask for it at the same time; it caches the creation task (covered by a test).
- Pages that need data before their plot attaches (e.g. an experiment preset) render the plot only after loading it.
