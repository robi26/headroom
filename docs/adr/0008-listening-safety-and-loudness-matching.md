# 0008. Listening safety and loudness matching

- Status: Accepted
- Amended by: [0011](0011-analyzer-and-engine-refinements.md), [0012](0012-eq-correction-exercise.md)
- Date: 2026-11-29

## Context

Ear training means long listening sessions, often on headphones, with large EQ boosts and test tones. Two problems follow:

1. **Hearing safety**: a +12 dB boost at 4 kHz, or a full-scale sine, can be loud and tiring.
2. **Loudness bias**: a boosted signal is louder, and louder sounds "better" or simply "different". In A/B tasks the user can then hear the level change instead of the tonal change.

## Decision

- **Master safety stage**: a fixed brick-wall limiter and a global output ceiling on the master bus that exercises cannot bypass.
- **Calibration on first run**: the user sets a comfortable level with pink noise at a reference level, and states the playback device (headphones, monitors, laptop or phone speakers). Small speakers can't reproduce 31.5–63 Hz, so those bands are left out of questions for them.
- **Loudness matching for A/B and EQ tasks**: path B gets a gain compensation so that A and B have the same perceived loudness. The compensation is computed offline per question (render a few seconds with `OfflineAudioContext`, measure K-weighted loudness, an approximation of LUFS) and applied as gain on path B. For generated signals it can be computed analytically.
- **Session hygiene**: suggest a short break after about 20 minutes, and fade in at the start of every playback (no hard starts).

## Consequences

- Questions take a few hundred ms longer to prepare (offline render); the next question is prepared while the current one plays.
- Loudness matching becomes a teaching point: an option "turn off level matching" can show users how much loudness fools the ear.
