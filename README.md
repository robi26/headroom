# Headroom

Learn and train audio technician skills. **Explore** every parameter with live visualizations to hear and see what it does, then **Train** with scored exercises: recognise frequencies, hear EQ changes, match EQ curves, and later learn how compressors sound.

- Plan and milestones: [docs/plan.md](docs/plan.md)
- Architecture decisions: [docs/adr](docs/adr/README.md)

Stack: Blazor WebAssembly (C#) for UI and domain logic, a TypeScript Web Audio engine, local-first storage in IndexedDB.

## Development

Requirements: .NET 10 SDK and Node.js 24 LTS.

```sh
dotnet watch --project src/Headroom.Web   # run the app; also rebuilds the audio engine
dotnet test                               # C# tests (xUnit, bUnit)
cd src/audio-engine && npm test           # audio engine tests (Vitest)
```

The first build runs `npm ci` in `src/audio-engine` and bundles it into `src/Headroom.Web/wwwroot/js/audio-engine.js` (ADR-0002). For C#-only work without Node.js, add `-p:SkipAudioEngineBuild=true`.

The component playground with design tokens and an audio-engine smoke test is at `/playground`.

| Path | What |
|---|---|
| `src/Headroom.Core` | Domain logic: frequencies, processor specs, later exercises and scoring |
| `src/Headroom.Web` | Blazor WebAssembly PWA: pages, components, styling |
| `src/audio-engine` | TypeScript Web Audio engine |
| `tests/` | xUnit and bUnit tests |
