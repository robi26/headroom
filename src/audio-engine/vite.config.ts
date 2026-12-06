import { defineConfig } from 'vitest/config';

// Library build: ES modules that Blazor imports via JS interop (ADR-0002, ADR-0003).
//   audio-engine.js     engine and widgets
//   limiter-worklet.js  AudioWorklet processor, loaded by the engine with addModule()
//   storage.js          IndexedDB settings, sessions and results (ADR-0004)
//   shortcuts.js        page-wide keyboard shortcuts for exercises
//   page.js             browser languages and the document language (ADR-0014)
//   pwa.js              updates and installing the app (M4)
export default defineConfig({
  build: {
    lib: {
      entry: {
        'audio-engine': 'src/index.ts',
        'limiter-worklet': 'src/limiter-worklet.ts',
        storage: 'src/storage.ts',
        shortcuts: 'src/shortcuts.ts',
        page: 'src/page.ts',
        pwa: 'src/pwa.ts',
      },
      formats: ['es'],
      fileName: (_format, name) => `${name}.js`,
    },
    outDir: '../Headroom.Web/wwwroot/js',
    emptyOutDir: false,
    sourcemap: true,
    target: 'es2022',
  },
  test: {
    environment: 'node',
    include: ['src/**/*.test.ts'],
  },
});
