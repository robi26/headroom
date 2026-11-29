import { defineConfig } from 'vitest/config';

// Library build: one ES module that Blazor imports via JS interop (ADR-0002, ADR-0003).
export default defineConfig({
  build: {
    lib: {
      entry: 'src/index.ts',
      formats: ['es'],
      fileName: () => 'audio-engine.js',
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
