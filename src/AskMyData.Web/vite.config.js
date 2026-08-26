import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

export default defineConfig({
  plugins: [react()],
  server: {
    allowedHosts: [
      'cost-client-october.ngrok-free.dev'
    ],
    proxy: {
      '/api': {
        target: 'http://localhost:5164',
        changeOrigin: true,
        secure: false,
      },
      '/ask': {
        target: 'http://localhost:5164',
        changeOrigin: true,
        secure: false,
      }
    }
  }
})