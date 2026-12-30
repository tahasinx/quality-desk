import react from '@vitejs/plugin-react';
import { defineConfig } from 'vite';

const api = 'http://localhost:5080';
export default defineConfig({
  plugins: [react()],
  build: { outDir: '../src/QualityDesk.Api/wwwroot', emptyOutDir: true, assetsInlineLimit: 0 },
  server: { proxy: { '/api': api } },
});
