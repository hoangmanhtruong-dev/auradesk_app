import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';
import path from 'path';
import { fileURLToPath } from 'url';

const __dirname = path.dirname(fileURLToPath(import.meta.url));

export default defineConfig({
  plugins: [react()],
  clearScreen: false,
  server: {
    port: 1420,
    strictPort: true,
    watch: {
      // Tauri ghi binary vào target/; Vite không được quét các file đang bị khóa.
      ignored: ['**/src-tauri/**', '**/target/**'],
    },
  },
  resolve: {
    alias: {
      '@': path.resolve(__dirname, './src'),
    },
  },
  build: {
    outDir: 'dist',
    emptyOutDir: true,
    // Tránh sao chép trùng lặp 10.31 MB public/library vào dist/ (đã được đóng gói qua Tauri resources / MSIX library/).
    copyPublicDir: false,
    rollupOptions: {
      output: {
        manualChunks: {
          'framer-motion': ['framer-motion'],
          'react-vendor': ['react', 'react-dom', 'zustand'],
        },
      },
    },
  },
});
