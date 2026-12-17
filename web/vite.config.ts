import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// The React dev server (port 5173) forwards /api calls to the .NET API (port 5080),
// so the browser sees one origin and we avoid CORS problems during development.
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/api': 'http://localhost:5080',
    },
  },
})
