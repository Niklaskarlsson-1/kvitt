import react from '@vitejs/plugin-react';
import { defineConfig } from 'vitest/config';

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5174,
    // Under utveckling skickas anrop vidare till API:et.
    proxy: { '/api': 'http://localhost:5113' },
    // Exempelfakturorna ligger i mappen ovanför.
    fs: { allow: ['..'] },
  },
  test: {
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
    restoreMocks: true,
    unstubGlobals: true,
  },
});
