import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'
import cssInjectedByJsPlugin from 'vite-plugin-css-injected-by-js'

// Baut die gesamte Oberfläche zu EINER ES-Moduldatei, die Jellyfin als Plugin-Seite ausliefert.
export default defineConfig({
  define: { 'process.env.NODE_ENV': JSON.stringify('production') },
  plugins: [vue(), cssInjectedByJsPlugin()],
  build: {
    lib: { entry: 'src/main.js', formats: ['es'], fileName: () => 'YtDlpDownloaderVue.js' },
    outDir: 'dist',
    emptyOutDir: true
  },
  test: {
    environment: 'happy-dom',
    include: ['src/tests/**/*.test.js']
  }
})
