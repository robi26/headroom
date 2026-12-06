# 0015. Installed app, updates, keeping the data, and standing accessibility and phone checks

- Status: Proposed
- Date: 2026-12-05

## Context

M4 asks for an app that can be installed and works offline, that keeps the user's progress, and that
passes an accessibility check and works on a phone. Headroom is a static Blazor WebAssembly app
with all data in IndexedDB (ADR-0004), so the browser decides most of this: what is cached, when a
new version runs, and whether stored data survives when space runs low.

The Blazor template already registered a service worker that caches the published app. What was
missing: the fonts (`.woff2`) were not cached, a new version only ran after every tab was closed, and
nothing told the user. Training sessions live in memory, so an unasked reload ends one.

## Decision drivers

- A reload must never end a session the user did not choose to end.
- Works in Firefox too, which has no install prompt and asks the user before keeping data.
- No dialog or permission request the user did not start.
- Checks that keep running, not a one-off review.

## Options considered

1. **Update at once** (`skipWaiting` on install, reload on `controllerchange`): always current, but
   reloads in the middle of a session. Rejected.
2. **Update on the next visit only** (template default): never interrupts, but a tab left open runs
   the old version for days, and nobody knows why. Rejected.
3. **Wait, tell, let the user reload**: the new version installs in the background; a notice offers
   "Reload now" and, during a session, says that it ends it and that the answers are saved. Chosen.

For keeping data: asking on start would show Firefox's permission dialog to every first-time visitor.
Instead the Progress page shows whether the browser keeps the data, how much it is, and a button
to ask.

## Decision

- **Service worker** (`service-worker.published.js`): caches every published asset, fonts included; a
  new version waits and takes over when the page posts `skip-waiting`.
- **`js/pwa.js`** reports a waiting version (only when it replaces a running one) and checks for one
  when the app comes back to the front. `index.html` keeps Chromium's early install offer.
- **`IPlatform`** gives .NET the update, the install offer and the storage status, so components stay
  testable with a fake. The layout shows the update notice; Setup offers installing where the browser
  can; Progress shows "Your data" with a button that calls `navigator.storage.persist()`.
- **Standing checks** in the browser tests:
  - the smoke test runs axe-core (WCAG 2.1 A and AA) on every screen it reaches, results included,
    and fails on any finding;
  - it opens every page and one question of each exercise in a 390 × 844 frame (Firefox windows are
    at least 500 px wide) and fails if anything is wider than the screen, with axe there too;
  - `tests/e2e/offline.sh` publishes the app, lets the service worker cache it, stops the server and
    checks the app still starts, opens a deep link, reads its data and loads its fonts.

## Consequences

- Updates need one click; the notice explains it. The update logic is unit-tested (Vitest); the full
  update path in a browser is not, since it needs two published versions.
- Installing is offered only in Chromium-based browsers; Safari and Firefox users use the browser's
  own menu. The manifest describes the app for front-of-house engineers.
- axe catches what can be checked automatically (names, roles, contrast of text, attributes); it does
  not replace trying the app with a screen reader and the keyboard. Two findings were fixed: plot
  nodes (sliders) used `aria-selected`, now `aria-current`; answer bands were named "1 kHz band" while
  showing "1k", now "1k, 1 kHz band", so voice control finds them.
- On phones the header uses two rows; a set listening level shrinks to its icon.
- CI publishes the app once more for the offline test (about a minute).
