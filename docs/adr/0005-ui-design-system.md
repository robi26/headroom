# 0005. Custom design system for the UI

- Status: Accepted
- Date: 2026-11-29

## Context

An appealing GUI is the top priority. The central parts of the UI are audio-specific: frequency band pickers, EQ curves, rotary knobs, faders, spectrum displays, A/B switches and score feedback. General-purpose Blazor component libraries (MudBlazor, Fluent UI Blazor, Radzen) give forms, tables and dialogs a recognisable look of their own (Material, Microsoft Fluent and so on) but none of the controls above.

## Decision drivers

- A distinctive look that feels like studio gear, not like an admin dashboard.
- The audio controls must look and feel good on mouse, touch and keyboard.
- Dark theme by default (studio convention), light theme available.
- Accessible: keyboard operable, sufficient contrast, no meaning by colour alone.

## Options considered

1. **Component library + theme**: fast for forms and dialogs; the audio controls still have to be built by hand, and two visual languages are likely to clash.
2. **Custom design system**: design tokens as CSS custom properties (colour, spacing, type, radius, motion), a small set of own base components, and bespoke audio controls. More upfront work, one coherent look.

## Decision

Option 2. The scope of general UI is small (navigation, cards, buttons, dialogs, toasts, a stats page), so building it ourselves costs little.

- Tokens in `wwwroot/css/tokens.css`; scoped CSS (`.razor.css`) per component.
- Visualizations are a core part of the design, not decoration: in Explore mode (ADR-0009) they are how users understand what a parameter does. Spectrum, curves, meters and continuously dragged controls are rendered by the TS engine (ADR-0010) using the same design tokens.
- Motion is used for feedback (right/wrong, score reveal) and respects `prefers-reduced-motion`.
- Before building screens, make a visual design (mock-up) of the main screens: home (Explore / Train), the Explore playground with EQ and visuals, an exercise in progress, the result reveal, and progress stats.

## Consequences

- The first milestone includes a design pass and a component playground page.
- If general UI grows a lot (complex forms, data grids), revisit this with a headless or library option for those parts only.
