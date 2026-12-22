import { fileURLToPath, URL } from 'node:url';
import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';
import tailwindcss from '@tailwindcss/vite';

export default defineConfig({
  plugins: [react(), tailwindcss()],
  // Một file CSS như trước: tách theo màn hình sẽ làm thứ tự cascade phụ thuộc trang đã mở.
  build: { cssCodeSplit: false },
  resolve: {
    alias: {
      '@': fileURLToPath(new URL('./src', import.meta.url)),
    },
  },
  server: {
    port: 5173,
    proxy: {
      '/api': { target: process.env.QTKD_API_PROXY ?? 'https://localhost:7156', secure: false },
      '/ky/bang-thanh-toan/': {
        target: process.env.QTKD_API_PROXY ?? 'https://localhost:7156',
        secure: false,
        rewrite: (path) => path.replace(/^\/ky\/bang-thanh-toan\/([A-Za-z0-9_-]{64})(?=\/|$)/, (_, key: string) => {
          const bytes = Buffer.from(key, 'base64url');
          const id = bytes.subarray(0, 16).toString('hex');
          const session = [id.slice(0, 8), id.slice(8, 12), id.slice(12, 16), id.slice(16, 20), id.slice(20)].join('-');
          return `/api/v1/payment-signing/public/${session}/${bytes.subarray(16).toString('hex').toUpperCase()}`;
        }),
      },
    },
  },
});
