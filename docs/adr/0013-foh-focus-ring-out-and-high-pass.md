# 0013. Front-of-house focus: ring out and high-pass exercises

- Status: Proposed
- Date: 2026-12-01
- Amends: ADR-0007, ADR-0003

## Context

Stephan set the audience on 2026-12-01: Headroom trains **front-of-house (FOH) live sound engineers**. Generic ear training (frequency recognition, EQ boost/cut ID) stays useful as a foundation, but the skills that matter at a show are different: pulling feedback fast, setting high-pass filters at soundcheck, and fixing a channel's sound with the console EQ.

## Decision drivers

- Train the moves made at a console, with the console's tools.
- Decide by ear: no analyser while answering (ADR-0009), as a wedge that starts to ring mid-song gives no time for one.
- Score objectively, so progress can be measured.

## Options considered

- **Graphic EQ as the main tool**: 31-band GEQs live on PA and monitor buses, but at FOH every channel has a high-pass and a parametric EQ (shelves and bells), and feedback is usually pulled with a narrow bell. Rejected as the main tool; it may come later for system tuning.
- **Ring out by naming a band on a grid**: quick to build, but not the move made at the console. Rejected in favour of sweeping a notch.
- **High-pass set by judgement** ("as high as possible without thinning"): closest to the task, but the score would be an opinion. Rejected in favour of matching a hidden HPF.

## Decision

**Console tools.** Exercises use console-style channel processing: bells, shelves and a high-pass filter. The engine gains two high-pass kinds: `highpass` (12 dB/octave, 2nd-order Butterworth) and `highpass24` (24 dB/octave, two Butterworth stages, Q 0.541 and 1.307; one processor, two filter nodes). Web Audio takes a high-pass's Q in dB, so the engine converts the linear Q that .NET and the cookbook use (amends ADR-0003).

**Ring out.** After Play, a feedback-like ring (a sine) starts after 1.5–3.5 s and grows (e.g. from −30 dBFS by 2 dB/s, up to −9 dBFS; the safety limiter stays in place). It enters the graph before the chain, so the user's notch on path B acts on it like on a real feedback loop. The user's tool is a narrow console bell (−12 dB, Q 8) whose gain and Q are locked; they sweep it by dragging, a slider or the arrow keys. Once the notch cuts the ring by at least 6 dB the loop is broken and the ring dies away. Score: 10 points if pulled within 4 s of the ring's start, one less every 2 s after that, at least 3 for a pulled ring; a ring not pulled within 25 s, or given up, scores 0. Levels: clear ring 250 Hz–4 kHz → quiet start → 125 Hz–8 kHz. After the answer the ring can be heard again with and without the notch.

**High-pass.** A reference plays with a hidden console HPF (50–400 Hz); the user's HPF of the same slope starts at 20 Hz, as a console's HPF when switched in, and they sweep it until "Yours" sounds like "Reference". Both play on path B and only the corner changes, so switching never clicks. Score by the corner error in octaves: full points within 1/6 octave (1/12 on level 3), none from one octave. Levels: 24 dB/oct → 12 dB/oct (gentler, harder to hear) → 24 dB/oct within 1/12 octave. The reveal draws the reference dashed next to the user's curve.

**Sources.** Like EQ correction (ADR-0012): pink noise or one of the user's own tracks, for example a multitrack mix of a live show. Bundled live material (vocals, drums, full band) needs licensed clips (ADR-0006).

**Train page.** Grouped into "At the console" (ring out, high-pass, EQ correction) and "Ear basics" (frequency recognition, EQ boost/cut ID).

## Consequences

- The plot can draw curves from settings (not from the chain) and a dashed reference curve; the engine can compute responses of processors that are not in the chain.
- A shared `IAnswerRecord` lets every exercise store its own answer shape in the append-only results store.
- Not yet covered: vocal and instrument sources for the high-pass and ring-out exercises (licensed clips), two rings at once, ringing out wedges with a GEQ, delay and time alignment, and vocal compression. Those are candidates for later milestones.
