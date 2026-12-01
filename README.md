# Headroom

Learn and train audio technician skills, aimed at front-of-house live sound engineers. **Explore** every parameter with live visualizations to hear and see what it does, then **Train** with scored exercises: recognise frequencies, hear EQ changes, match EQ curves, and later learn how compressors sound.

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

### Browser smoke test

Unit tests run against fakes. `tests/e2e/run.sh` checks the real thing in headless Firefox: JS interop, the AudioWorklet limiter, audio levels at the output, canvas drawing, IndexedDB, and changes going both ways between the TypeScript widgets and .NET. It needs a built app, Firefox and geckodriver, and runs in CI after the unit tests.

```sh
dotnet build && tests/e2e/run.sh
```

Screenshots and logs go to `tests/e2e/artifacts/`.

On Linux, `dotnet watch` may stop with "The configured user limit (128) on the number of inotify instances has been reached". Raise the limit once:

```sh
echo 'fs.inotify.max_user_instances = 1024' | sudo tee /etc/sysctl.d/60-inotify.conf
sudo sysctl --system
```

Or run without inotify (more CPU): `DOTNET_USE_POLLING_FILE_WATCHER=1 dotnet watch --project src/Headroom.Web`.

### Languages

Headroom is in English and German (ADR-0014). Texts live in `src/Headroom.Web/Resources/Strings.resx` (English) and `Strings.de.resx` (German), the guided experiments in `wwwroot/data/experiments.json` and `experiments.de.json`. Every new text needs a key in both resource files; `LocalizationTests` fails otherwise. German uses "du", Swiss spelling (ss, no ß) and the console jargon engineers use at the desk.

| Path | What |
|---|---|
| `src/Headroom.Core` | Domain logic: frequencies, processor specs, exercises, scoring, loudness matching |
| `src/Headroom.Web` | Blazor WebAssembly PWA: pages, components, styling |
| `src/audio-engine` | TypeScript Web Audio engine |
| `tests/` | xUnit and bUnit tests; `tests/e2e` browser smoke test |
| `src/Headroom.Web/wwwroot/fonts` | Self-hosted Sora, Inter and JetBrains Mono (SIL Open Font License 1.1) |
