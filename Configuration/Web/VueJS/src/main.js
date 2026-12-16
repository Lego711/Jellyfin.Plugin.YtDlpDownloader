import { createApp } from 'vue'
import './style.css'
import App from './App.vue'

let app = null

function mount(container) {
  if (app) return
  app = createApp(App)
  app.mount(container)
}

function unmount() {
  if (!app) return
  app.unmount()
  app = null
}

// Jellyfin lädt dieses Modul einmal, ruft aber bei jedem Seitenaufbau die Default-Funktion
// (data-controller) mit der neuen Seite auf. Nur dort angehängte Handler überleben die Navigation.
function attach(page) {
  if (!page || page.__ytdAttached) return
  page.__ytdAttached = true
  page.addEventListener('pageshow', () => {
    const el = page.querySelector('#ytdApp')
    if (el) { unmount(); mount(el) }
  })
  page.addEventListener('pagehide', unmount)
}

export default function YtDlpDownloaderPage(view) {
  attach(view)
}

if (!window.Dashboard) {
  // Standalone/Vorschau: sofort einhängen
  const el = document.getElementById('ytdApp')
  if (el) mount(el)
}
