import react from '@vitejs/plugin-react'
import { loadEnv } from 'vite'
import { defineConfig } from 'vitest/config'

// https://vite.dev/config/
export default defineConfig(({ mode }) => {
  // Read by this file only; BACKEND_ variables are not exposed to browser code.
  const { BACKEND_URL } = loadEnv(mode, import.meta.dirname, 'BACKEND_')

  return {
    plugins: [react()],
    server: {
      proxy: BACKEND_URL ? { '/api': BACKEND_URL } : undefined,
    },
    test: {
      environment: 'jsdom',
    },
  }
})
