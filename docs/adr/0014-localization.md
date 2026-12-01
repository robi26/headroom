# 0014. Localisation: English and German

- Status: Proposed
- Date: 2026-12-01

## Context

The plan left open whether Headroom is English only or also German. Stephan decided on 2026-12-01: the app is multilingual, at least English and German. The audience is front-of-house engineers (ADR-0013), many of them German-speaking, in Switzerland among others.

## Decision drivers

- Every text the user sees, including screen-reader labels, in their language.
- Adding a third language later must not mean touching every page again.
- Technical terms as engineers use them at the console.

## Decision

**Mechanism.** Standard .NET localisation: `IStringLocalizer<Strings>` with `Resources/Strings.resx` (English, the neutral language) and `Strings.de.resx`. `_Imports.razor` injects it as `L` into every component. Keys are `Area.Name` (`Train.Heading`, `Ring.PulledIn`); arguments use `{0}` placeholders. Sentences that carry values in mono use `L.WithValues(...)`, which HTML-encodes everything (track names come from the user).

**Language choice.** On the first visit the browser's language decides (`de-*` → German, anything unsupported → English). The header has a switch; the choice is stored with the other settings (ADR-0004). Blazor WebAssembly loads a culture's resources when the host starts, so the culture is set in `Program.cs` before `RunAsync`, and switching reloads the page. `<html lang>` follows the language (screen readers, CSS `:lang()`). Static texts in `index.html` (loading, error bar) use a browser-language guess and per-language spans.

**German style** (Stephan's choice): "du"; Swiss orthography, so "ss" and never "ß" (a test enforces it); culture `de-CH`, so dates read "1. Dez." and the decimal separator stays a point, as on console displays. Console jargon stays English where engineers use it at the desk: Gain, Q, Bell, Shelf, High-Pass/HPF, Notch, Feedback, Ring out, Boost/Cut, Peak; everything else is German.

**Where texts live.**
- Pages and components: the resources.
- Exercise names, descriptions and level summaries: the resources too (`Exercise.{slug}.Name`, `Level.…`); the catalogs in Headroom.Core keep the data and English descriptions for code and tests, so Core stays language-free.
- Guided experiments: one JSON file per language (`experiments.json`, `experiments.de.json`) with the same ids, steps and presets; a test checks they match step for step.
- Texts the TypeScript widgets write themselves (aria labels, meter readout, band descriptions) are a small dictionary in `i18n.ts`, chosen by `<html lang>`.
- Errors from JavaScript that reach the user (track import) are codes (`headroom:too-large:200`) that .NET turns into text.
- The developer component playground (`/playground`) stays English.

**Guards.** Tests check that every key exists in both languages with the same placeholders, that every key the sources ask for (literal or built from enums and catalogs) exists, that pages render in German, and the browser smoke test switches to German and back.

## Consequences

- A new language needs a `Strings.xx.resx`, an `experiments.xx.json`, an entry in `Languages.Supported` and in `i18n.ts`; the tests list anything missing.
- Contributors add a key to both resource files for every new text; the completeness test fails otherwise.
- Units and numbers stay invariant (`1.2 kHz`, `Q 1.41`) in every language.
