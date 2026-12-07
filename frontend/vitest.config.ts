import { defineConfig } from 'vitest/config';

export default defineConfig({
  test: {
    environment: 'jsdom',
    hookTimeout: 120_000,
    maxWorkers: 2,
  },
});
