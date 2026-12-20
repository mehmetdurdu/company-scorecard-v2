/// <reference types="vitest/config" />
import react from '@vitejs/plugin-react';
import { defineConfig } from 'vite';

// Dev: the SPA and the API share one origin through the proxy, so the refresh cookie
// (SameSite=Strict, Path=/api/auth) works without CORS.
export default defineConfig({
  plugins: [react()],
  server: {
    proxy: {
      '/api': { target: 'https://localhost:7082', changeOrigin: false, secure: false },
    },
  },
  test: {
    environment: 'jsdom',
    globals: true,
    setupFiles: ['./src/test/setup.ts'],
    // resource hygiene: no watch, one worker pool, deterministic mode (docs/testing.md, Determinism)
    watch: false,
    env: { VITE_TEST_MODE: 'true', TZ: 'Europe/Istanbul' },
  },
});
