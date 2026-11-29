# 0010. Visualizations and interactive controls

- Status: Accepted
- Amended by: [0011](0011-analyzer-and-engine-refinements.md)
- Date: 2026-11-29

## Context

Visualizations are key to the learning experience (ADR-0009) and a large part of how appealing the app looks (ADR-0005). They must be smooth (60 fps), accurate (a teaching tool must not show a prettier lie), and some of them are also controls: the user drags EQ points on the curve itself.

## Decision drivers

- What you see is what you hear: visuals come from the real audio graph, not a separate model.
- Smooth under continuous input (dragging, sweeping) with no audio clicks or zipper noise.
- Crisp on HiDPI screens, themed by the design tokens, usable with touch and keyboard.
- Ready for compressor visuals later.

## Options considered

1. **Blazor components handle drag events and call the engine for each move**: simple ownership, but every pointer move re-renders a component and crosses interop; risk of lag on slower devices.
2. **Interactive visual widgets written in TypeScript, hosted by thin Blazor components**: TS handles pointer input, updates audio and drawing in the same frame, and reports value changes to .NET (throttled, plus a final "change ended" event). Blazor sets values programmatically (presets, questions, reset).
3. **Rendering**: SVG for everything (easy hit-testing and styling, slow for dense data), Canvas 2D (fast, manual hit-testing), WebGL (fastest, most complex).

## Decision

- Option 2 for interaction: continuously dragged controls (EQ curve nodes, knobs, faders, sweep handles) are TS widgets; buttons, pickers and the rest of the UI stay Blazor.
- Rendering: **Canvas 2D for high-rate data** (spectrum, meters, scope, spectrogram) and **SVG for interactive overlays** (EQ nodes, handles, axes labels). WebGL only if profiling shows Canvas 2D can't keep up, e.g. for the spectrogram.
- All audio parameter changes are smoothed (`setTargetAtTime`, ~10–30 ms) so dragging never clicks.
- Colours, fonts and line widths are read from the CSS design tokens, so visuals follow the theme (dark/light) automatically. Canvases are sized by `devicePixelRatio`.

**Visualization catalogue**

| Visual | Use | Notes |
|---|---|---|
| Spectrum analyzer | Explore, result reveal | Log frequency axis 20 Hz–20 kHz, dBFS; fractional-octave smoothing (1/3–1/24 oct) selectable; optional +3 dB/oct display tilt so pink noise reads flat; peak hold |
| A/B spectrum overlay | Explore, result reveal | One `AnalyserNode` per path; difference shown as a shaded area |
| EQ curve | Explore, EQ matching | Drawn from `getFrequencyResponse()` of the actual nodes; sum curve plus faint per-band curves; draggable nodes (frequency/gain), scroll or pinch for Q |
| Spectrogram (waterfall) | Explore | Frequency over time; makes sweeps and transients visible |
| Level meters | Everywhere | Peak + RMS / short-term loudness, clip indicator |
| Oscilloscope | Explore, later compressors | Time domain; shows envelopes and attack/release |
| Compressor transfer curve | Later | Input vs output dB, live dot for the current level, knee drawn |
| Gain reduction meter and history | Later | Scrolling gain-reduction graph against the input envelope |

Accessibility: every draggable widget also has keyboard control (arrow keys, with modifiers for fine/coarse steps) and exposes its value through ARIA (`role="slider"`, `aria-valuetext` like "1.2 kHz, +6 dB").

## Consequences

- The TS engine grows a widget layer next to the audio graph. It needs its own tests (Vitest for value mapping, and a visual check page in the component playground).
- .NET receives values a bit later than the audio changes (throttled), which is fine because .NET only stores and displays them.
- Train mode must be able to hide individual visuals per question (ADR-0009).
