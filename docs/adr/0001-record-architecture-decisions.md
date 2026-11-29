# 0001. Record architecture decisions

- Status: Accepted
- Date: 2026-11-29

## Context

Headroom is a new app for learning and testing audio technician skills (frequency recognition first, compressors later). We want the reasons behind technical choices to stay visible as the app grows, and to change decisions on purpose rather than by drift.

## Decision

We use Architecture Decision Records in `docs/adr/`, following the rules in [README.md](README.md) and the format in [template.md](template.md). A decision is "significant" if it is hard to reverse, affects more than one part of the app, or someone would ask "why did we do it this way?" in six months.

## Consequences

- New decisions start as `Proposed` and move to `Accepted` once agreed.
- Small, easily reversed choices (a CSS variable name, a helper class) don't need an ADR.
