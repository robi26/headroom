# 0012. EQ correction exercise

- Status: Accepted
- Date: 2026-12-01
- Amends: ADR-0007, ADR-0008

## Context

ADR-0007 plans an "EQ matching" exercise: adjust an EQ until it sounds like a hidden target. Stephan proposed a variant that is closer to everyday mixing work: a hidden EQ changes a track, and the user sets an EQ that undoes it, then sees the hidden EQ next to their own.

## Decision drivers

- Practise what engineers actually do: hear what is wrong with a sound and fix it.
- Reuse the editable plot, own tracks and curve-based scoring that already exist.
- Nothing during the question may give the hidden EQ away (ADR-0009).

## Options considered

1. **Matching** (ADR-0007): A = clean track with the hidden EQ, B = clean track with the user's EQ. The goal is a sound the user has never heard before.
2. **Correction**: A = the original, B = the hidden EQ followed by the user's EQ. The goal is the original, which is a familiar reference, and the task is the one met in practice.
3. **Both as modes**: same engine and scoring, more UI and tests for little extra learning.

## Decision

**Correction first.** Path A plays the source as it is; path B plays the hidden EQ, then the user's EQ. The user can listen to Original, Changed (hidden EQ only) and Corrected (hidden + own EQ). For "Changed", the user's bands stay in the chain at 0 dB, so switching only glides gains and never rebuilds filters.

**Visibility.** While the question is open the plot shows only the user's own EQ: the hidden bands are a prefix of path B's chain that the plot neither draws nor lets the user edit, and curves are computed from band settings (scratch filter nodes), not read from the chain. Spectra are hidden. The reveal draws the hidden EQ (dashed), the user's EQ and what is left over (their sum) as an area; spectra stay off there too, since they use a different dB scale and would cover the left-over area.

**Scoring** (refines ADR-0007's RMS rule). The remaining error is the RMS of (hidden + user) curve in dB over log-spaced points from 20 Hz to 20 kHz. Because a single bell covers a small part of that range, an absolute threshold would be meaningless; the score is relative to the hidden EQ's own RMS: `points = 10 × clamp(1 − remaining / hidden, 0, 1)`. Doing nothing gives 0, a perfect correction 10, making it worse 0. 8+ counts as correct, 5+ as close. A miss of a third of an octave on a one-octave bell scores about 5; a twelfth of an octave about 8 or more.

**Ladder** (ADR-0007): 1 bell, find the frequency (gain and Q preset on the user's band, and locked on the plot) → frequency and gain → frequency, gain and Q → two bells → shelf and bell. The user gets one band per hidden band, of the same filter type. Sessions have 5 questions.

**Sources.** Pink noise or one of the user's own tracks (ADR-0006). On tracks hidden bells stay within 125 Hz–8 kHz, where music reliably has content, until band coverage detection exists; small speakers raise the lower limit (ADR-0008).

**No loudness matching here** (exception to ADR-0008). A correct answer makes B identical to A, level included, so a level difference is part of the error the user should hear and fix. The hidden gains are moderate (6–12 dB) and the safety limiter stays in place.

**Sample rate.** The audio graph runs at a fixed 48 kHz (browser resampling at the output) so the curves and scores computed in .NET match the filters that are heard.

## Consequences

- The plot gains a hidden prefix, gain/Q locks and curves from settings; they can serve the matching variant later.
- Results store both EQs and the remaining error, so later statistics can show which kinds of mistake are common (frequency, gain, Q).
- Matching (option 1) can be added as a mode with the same scoring when there is demand.
- Weighting the error by the source's spectrum (an error where a track has no content is inaudible) is left for band coverage detection in M3.
