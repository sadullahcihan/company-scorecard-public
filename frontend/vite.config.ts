/// <reference types="vitest/config" />
import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

/** The one place the local API address lives: dev and preview proxy `/api` here (spec 0005, T1). */
export const API_TARGET = 'http://localhost:5080';

const apiProxy = { '/api': { target: API_TARGET, changeOrigin: false } };

// Frontend tests run in the Europe/Istanbul time zone (docs/testing.md, Determinism).
process.env.TZ = 'Europe/Istanbul';

export default defineConfig({
  plugins: [react()],
  server: { proxy: apiProxy },
  preview: { proxy: apiProxy },
  test: {
    environment: 'jsdom',
    // Form tests type through user-event across a 50-row page; on a loaded machine they pass the 5 s
    // default (verify 0006 R1 V-3). A ceiling, not a wait: a hung test still fails.
    testTimeout: 15_000,
    setupFiles: ['./src/test/setup.ts'],
    include: ['src/**/*.test.{ts,tsx}'],
    env: { TZ: 'Europe/Istanbul' },
    watch: false,
  },
});
