# 0009. Two equal modes: Explore and Train

- Status: Accepted
- Date: 2026-11-29

## Context

Headroom is not only a testing app. Users should be able to play with every setting to experience what each parameter does: sweep an EQ band across a vocal, widen and narrow Q, later turn up a compressor's ratio, and see and hear the effect at the same time. Testing alone tells users what they can't hear yet, but not how to learn it. Exploring builds the intuition that the tests then check.

## Decision drivers

- Learning by doing: hear a change and see it at the same time.
- What is explored and what is tested must sound identical, so practice transfers.
- Exploring must not leak answers into testing.

## Decision

The app has two modes, built on the same engine (ADR-0003) and the same processors:

**Explore** (unscored playground)
- Pick any source (ADR-0006), build a processor chain, and change every parameter live with immediate sound and visual feedback (ADR-0010).
- Bypass and A/B are available everywhere.
- **Guided experiments**: short, presented steps with a preset, a goal and an explanation, e.g. "Boost 9 dB with a narrow Q and sweep from 200 Hz to 5 kHz; notice where the vocal turns nasal", or "Same boost, now widen Q: what changes?". They are plain data (JSON), so adding one needs no code.
- Explore sessions are not scored. Only settings (favourite presets, recent sources) are stored.

**Train** (exercises and tests, ADR-0007)
- Scored questions and sessions, difficulty ladder, statistics.
- Visuals that would give away the answer (spectrum, EQ curve) are hidden while a question is open and revealed together with the result.

**Bridges between the modes**
- After every answer: "Open in Explore" loads the exact question (source, chain, A/B) into the playground so the user can listen again with visuals.
- From the stats page: weak bands link to a matching guided experiment.

## Consequences

- Explore needs no scoring, so it can ship before most exercises, and it tests the audio engine and visuals early (see plan, M1).
- Every processor needs, from the start, a full set of user-facing parameters with ranges, units, sensible defaults and a short explanation text, because Explore exposes all of them.
- Compressors later arrive in Explore first (play with threshold, ratio, attack, release, knee, makeup gain), then as exercises.
