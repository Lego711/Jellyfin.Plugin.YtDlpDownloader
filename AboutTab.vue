<script setup>
import { ref, onMounted } from 'vue'
import { api } from '../api'

const version = ref('')
const error = ref('')

onMounted(async () => {
  try {
    version.value = (await api.about())?.version || ''
  } catch (e) {
    error.value = e.message
  }
})
</script>

<template>
  <div>
    <div class="card" data-testid="about">
      <h2>yt-dlp Downloader</h2>
      <p>Version <strong data-testid="about-version">{{ version || '…' }}</strong></p>
      <p v-if="error" class="msg err">{{ error }}</p>
      <p class="muted">Ein Add-on für Jellyfin, das Videos und Audio per Suche oder URL mit yt-dlp herunterlädt, in die Bibliotheken einsortiert und Kanäle oder Playlists abonnieren kann.</p>
    </div>

    <div class="card">
      <h3>Herkunft und Abgrenzung</h3>
      <p>Dieses Plugin ist ein <strong>Add-on für Jellyfin</strong>. Es stammt <strong>weder vom yt-dlp-Team noch von YouTube</strong> und steht in keiner Verbindung zu diesen. yt-dlp, YouTube und Jellyfin sind Projekte bzw. Marken ihrer jeweiligen Inhaber.</p>
      <p>Lade nur Inhalte herunter, zu denen du die Rechte hast, und beachte die Nutzungsbedingungen der jeweiligen Seiten.</p>
    </div>

    <div class="card">
      <h3>Entwicklung</h3>
      <p>Vibe-coded mit Claude (Sonnet 5.5, Anthropic) – nicht für den Produktiveinsatz gedacht. Nutzung auf eigene Gefahr.</p>
      <p class="muted">Die Oberfläche ist angelehnt an <a href="https://github.com/CatNoir2006/jellyfin-plugin-MediathekViewDL" target="_blank" rel="noopener noreferrer" style="color:var(--accent)">jellyfin-plugin-MediathekViewDL</a> von CatNoir2006. Es wurde kein Quelltext von dort übernommen.</p>
      <p class="muted"><a href="https://github.com/Lego711/Jellyfin.Plugin.YtDlpDownloader" target="_blank" rel="noopener noreferrer" style="color:var(--accent)">Projektseite auf GitHub</a></p>
    </div>
  </div>
</template>
