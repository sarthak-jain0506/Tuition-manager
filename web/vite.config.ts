import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';
import { VitePWA } from 'vite-plugin-pwa';

export default defineConfig({
  plugins: [
    react(),
    VitePWA({
      registerType: 'autoUpdate',
      manifest: {
        name: 'Tuition Desk',
        short_name: 'Tuition',
        description: 'Students, fees, attendance and reminders',
        lang: 'hi',
        theme_color: '#0F766E',
        background_color: '#F6F7F5',
        display: 'standalone',
        start_url: '/',
        icons: [{ src: '/icon.svg', sizes: 'any', type: 'image/svg+xml', purpose: 'any maskable' }],
      },
      workbox: {
        navigateFallback: '/index.html',
        // API calls are never cached: offline changes go to the outbox instead.
        navigateFallbackDenylist: [/^\/api/, /^\/hubs/],
      },
    }),
  ],
  server: {
    proxy: {
      '/api': 'http://localhost:8080',
      '/hubs': { target: 'http://localhost:8080', ws: true },
    },
  },
});
