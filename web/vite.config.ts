import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

// La build finisce in wwwroot dell'API: in produzione un solo container serve API e frontend.
export default defineConfig({
  plugins: [react()],
  build: {
    outDir: '../src/FitPlan.Api/wwwroot',
    emptyOutDir: true,
  },
  server: {
    proxy: { '/api': 'http://localhost:5280', '/health': 'http://localhost:5280' },
  },
})
