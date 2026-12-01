# 0007. Exercise model and scoring

- Status: Accepted
- Amended by: [0012](0012-eq-correction-exercise.md), [0013](0013-foh-focus-ring-out-and-high-pass.md)
- Date: 2026-11-29

## Context

This ADR covers Train mode (ADR-0009). Explore mode is unscored. v1 has four exercise types (scope accepted):

1. **Frequency recognition**: hear a sound (sine or narrow-band noise), name its frequency.
2. **EQ boost/cut identification**: a band is boosted or cut on a source, name the band.
3. **Before/after A/B**: toggle between dry and processed; say whether it's a boost or a cut, and by how much.
4. **EQ matching**: adjust an EQ until it sounds like a hidden target.

Compressor exercises are planned later and must fit the same model.

## Decision drivers

- All exercises share the same loop: prepare a source, play reference (A) and processed (B), ask, score, store. Session flow, storage, statistics and the future sync format should be built once.
- Scores must be fair across the whole spectrum and match how hearing works.
- Scores should reward what the user actually hears, not how they got there.
- Difficulty must grow in small, understandable steps.
- Questions must be reproducible (tests, and possibly a teacher giving a class the same test later).

## Options considered

1. **Separate code per exercise type**: quick for the first exercise, but session handling, storage and stats are duplicated, and results can't be compared across types. Rejected.
2. **Errors measured in Hz**: simple, but unfair. 100 Hz off is a full octave at 200 Hz and nothing at 8 kHz. Rejected.
3. **EQ matching scored by parameter distance** (how far frequency, gain and Q are from the target): different settings can sound almost the same (a wide +4 dB boost and a narrower +6 dB boost; 1 kHz vs 1.1 kHz). This would punish answers that sound right. Rejected in favour of comparing curves.

## Decision

**One model for all exercises.** An `ExerciseDefinition` (type + difficulty level) produces `Question`s; a question has a source, a reference chain (A), a processed chain (B), an answer space and a correct answer. A `Session` is a run of N questions. Results are stored per answer (ADR-0004). This lives in `Headroom.Core`, using a seeded random generator so questions can be reproduced. The same `Question` can be opened in Explore after answering (ADR-0009).

**Frequencies on a log scale.** Hearing perceives frequency roughly logarithmically (each doubling, an octave, feels like the same step), and EQ bands are spaced the same way. Answers use the ISO octave centres (31.5, 63, 125, 250, 500, 1k, 2k, 4k, 8k, 16k Hz) and later third-octave centres. Errors are measured in octaves: `|log2(answer / truth)|`.

**Scoring per type** (answer shapes differ, so one formula can't fit all)

| Type                  | Score                                                                 |
|-----------------------|-----------------------------------------------------------------------|
| Frequency recognition | Full points for the exact band, partial points within ±1 band, else 0. A one-octave-wide boost spills into neighbouring bands, so the next band is close, not wrong. |
| EQ boost/cut ID       | Same as above, plus a bonus for getting boost vs cut right            |
| A/B                   | Direction right or wrong; amount scored by dB error                   |
| EQ matching           | RMS difference in dB between the target and user curves, sampled at log-spaced points from 20 Hz to 20 kHz (`getFrequencyResponse`), so every octave counts equally |

**Difficulty ladder** (per exercise, the user moves up after reaching a set accuracy). Each step changes one thing:

- Bands: 3 wide bands → 10 octave bands → 31 third-octave bands (finer grid)
- Gain: ±12 dB → ±6 dB → ±3 dB (subtler changes). Cuts come after boosts; hearing something missing is commonly considered harder than hearing something added, to be checked against real user data.
- Source: pink noise → single instrument → full mix → user tracks. Pink noise has even energy per octave and nothing that masks the change; in a full mix, instruments mask each other.
- EQ matching: frequency only → frequency + gain → + Q → two bands

Visuals that reveal the answer are hidden while a question is open (ADR-0009, ADR-0010).

## Consequences

- Progress statistics can show accuracy per band, so each user sees their own weak spots and gets a link to a matching guided experiment in Explore.
- Compressors later: new exercise types (e.g. "which ratio?", "fast or slow attack?") reuse questions, sessions and the A/B engine; only the processor spec and answer space are new.
- Exact point values and promotion thresholds are tuning, not architecture; they live in configuration and change through playtesting without an ADR.
