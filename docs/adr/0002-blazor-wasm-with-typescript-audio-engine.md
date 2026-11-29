# 0002. Blazor WebAssembly UI with a TypeScript audio engine

- Status: Accepted
- Date: 2026-11-29

## Context

Everything audible happens in the browser through the Web Audio API, which is a JavaScript API. The remaining choice is what the UI and app logic are written in. The developer's main stack is ASP.NET Core / Blazor, SQL and TypeScript. An appealing, polished GUI is the top non-functional requirement.

## Decision drivers

- Familiar stack, so time goes into the product instead of the tooling.
- Audio must be glitch-free and low-latency, independent of UI framework.
- Must run without a server in v1 (see ADR-0004), and work offline.
- Room for a backend later (sync, accounts) that can share domain code.

## Options considered

1. **Blazor WebAssembly + TypeScript audio module**: C# UI and domain logic, audio engine in TS called through JS interop. Static hosting, PWA template available. Domain code can be reused by a future ASP.NET Core API. Cost: larger first download than a pure JS app; an interop boundary to design (ADR-0003).
2. **Pure TypeScript SPA (Vite + React/Svelte)**: one language, smallest bundle, no interop. Cost: less familiar, no shared C# domain code with a future .NET backend.
3. **Blazor Server**: UI events travel over SignalR, so every slider move has network latency; needs a running server from day one. Rejected.

## Decision

Option 1. Solution layout:

```
src/
  Headroom.Core/        C# class library: exercises, generators, scoring, difficulty. No UI, no JS.
  Headroom.Web/         Blazor WebAssembly app (PWA): pages, components, styling.
  audio-engine/         TypeScript package, built with Vite (library mode) into Headroom.Web/wwwroot/js/.
tests/
  Headroom.Core.Tests/  xUnit
  Headroom.Web.Tests/   bUnit component tests
  audio-engine/         Vitest; DSP checks rendered with OfflineAudioContext
```

The TS build runs from an MSBuild target before the Blazor build, so `dotnet build` / `dotnet watch` stay the single entry point.

## Consequences

- Domain logic (what to play, how to score) lives in `Headroom.Core` and is unit-testable without a browser.
- Audio code is plain TS and testable in isolation.
- Requires Node.js in the dev and CI toolchain next to the .NET SDK.
