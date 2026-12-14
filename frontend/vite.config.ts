import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

// Loopback-only: anonymous dev proxy must never be reachable by arbitrary LAN peers.
export default defineConfig({
  plugins: [react()],
  server: { host: '127.0.0.1', proxy: { '/api': 'http://127.0.0.1:5080' } }
})
