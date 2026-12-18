<script setup>
import { ref, onMounted } from 'vue'
import { api } from '../api'
import { parseTypes, serializeTypes } from '../utils'
import ToolsPanel from './ToolsPanel.vue'
import PathPicker from './PathPicker.vue'

defineProps({ libraries: { type: Array, default: () => [] } })
const emit = defineEmits(['saved'])

const form = ref(null)
const rows = ref([])
const error = ref('')
const savedMsg = ref(false)
const saving = ref(false)
const sample = ref('Die große Reise | Ganzer Film 🎬 (HD) ★ - Abenteuer ｜ Doku')
const sampleResult = ref('')
const sampleError = ref('')

async function load() {
  try {
    const c = await api.getConfig()
    form.value = {
      UseManagedTools: !!c.UseManagedTools,
      AutoUpdateTools: !!c.AutoUpdateTools,
      YtDlpPath: c.YtDlpPath || '',
      FfmpegPath: c.FfmpegPath || '',
      DownloadPath: c.DownloadPath || '',
      OutputTemplate: c.OutputTemplate || '',
      MaxHeight: c.MaxHeight || 1080,
      AllowPlaylists: !!c.AllowPlaylists,
      DownloadSubtitles: !!c.DownloadSubtitles,
      SubtitleLangs: c.SubtitleLangs || 'de,en',
      LimitRateMBps: c.LimitRateMBps || 0,
      MaxParallel: c.MaxParallel || 1,
      ScanAfterDownload: c.ScanAfterDownload !== false,
      CleanFilenames: c.CleanFilenames !== false,
      CleanEmojis: c.CleanEmojis !== false,
      CleanPipes: c.CleanPipes !== false,
      RemovePhrases: c.RemovePhrases || ''
    }
    rows.value = parseTypes(c.MediaTypes)
  } catch (e) {
    error.value = e.message
  }
}

async function preview() {
  sampleError.value = ''
  try {
    const r = await api.cleanPreview({
      title: sample.value,
      cleanEmojis: form.value.CleanEmojis,
      cleanPipes: form.value.CleanPipes,
      removePhrases: form.value.RemovePhrases
    })
    sampleResult.value = r?.result ?? ''
  } catch (e) {
    sampleError.value = e.message
  }
}

function addRow() { rows.value.push({ name: '', folder: '', template: '' }) }
function removeRow(i) { rows.value.splice(i, 1) }

async function save() {
  saving.value = true
  error.value = ''
  try {
    await api.saveConfig({
      ...form.value,
      MaxHeight: Number(form.value.MaxHeight) || 1080,
      LimitRateMBps: Math.max(0, Number(form.value.LimitRateMBps) || 0),
      MaxParallel: Math.min(5, Math.max(1, Number(form.value.MaxParallel) || 1)),
      MediaTypes: serializeTypes(rows.value)
    })
    savedMsg.value = true
    setTimeout(() => (savedMsg.value = false), 2500)
    emit('saved')
  } catch (e) {
    error.value = e.message
  }
  saving.value = false
}

onMounted(load)
</script>

<template>
  <div class="card" style="padding:.4rem 1rem 1rem">
    <div v-if="!form && !error" class="empty"><span class="spin"></span></div>
    <p v-if="error" class="msg err">{{ error }}</p>

    <template v-if="form">
      <details class="acc" open>
        <summary>Tools (yt-dlp, deno, ffmpeg)</summary>
        <div class="inner">
          <label class="chk"><input v-model="form.UseManagedTools" type="checkbox" /><span>Vom Plugin verwaltete Tools verwenden<small>Installiert und aktualisiert die Tools im Jellyfin-Datenordner.</small></span></label>
          <label class="chk"><input v-model="form.AutoUpdateTools" type="checkbox" /><span>yt-dlp und deno täglich automatisch aktualisieren<small>Geplante Aufgabe unter Dashboard → Geplante Aufgaben.</small></span></label>
          <ToolsPanel />
          <div class="row" style="margin-top:1rem">
            <div class="field"><label>Pfad zu yt-dlp (Fallback)</label><input v-model="form.YtDlpPath" type="text" /></div>
            <div class="field"><label>Pfad zu ffmpeg (leer = ffmpeg von Jellyfin)</label><input v-model="form.FfmpegPath" type="text" /></div>
          </div>
        </div>
      </details>

      <details class="acc" open>
        <summary>Pfade</summary>
        <div class="inner">
          <h3>Standard-Zielordner</h3>
          <PathPicker v-model="form.DownloadPath" :libraries="libraries" />
          <div class="field" style="margin-top:1rem">
            <label>Standard-Dateinamen-Template (yt-dlp)</label>
            <input v-model="form.OutputTemplate" type="text" />
            <p class="muted">Gilt, wenn ein Medientyp kein eigenes Template hat.</p>
          </div>
        </div>
      </details>

      <details class="acc">
        <summary>Medientypen</summary>
        <div class="inner">
          <p class="muted">Beim Standard-Zielordner legt jeder Typ einen eigenen Unterordner an (Spalte „Ordner“). Wählst du beim Download selbst einen Zielordner, landet die Datei direkt dort, der Typ bestimmt dann nur das Template. Das Template ist optional.</p>
          <table class="tbl" data-testid="types-table">
            <thead><tr><th>Name</th><th>Ordner</th><th>Template (optional)</th><th></th></tr></thead>
            <tbody>
              <tr v-for="(r, i) in rows" :key="i">
                <td><input v-model="r.name" type="text" /></td>
                <td><input v-model="r.folder" type="text" /></td>
                <td><input v-model="r.template" type="text" placeholder="%(uploader)s/%(title)s [%(id)s].%(ext)s" /></td>
                <td><button class="btn icon" title="Entfernen" @click="removeRow(i)">✕</button></td>
              </tr>
            </tbody>
          </table>
          <button class="btn sm" style="margin-top:.6rem" @click="addRow">+ Typ hinzufügen</button>
        </div>
      </details>

      <details class="acc">
        <summary>Dateinamen</summary>
        <div class="inner">
          <label class="chk"><input v-model="form.CleanFilenames" type="checkbox" data-testid="clean-master" /><span>Dateinamen bereinigen<small>Entfernt störende Teile aus Titeln, bevor die Datei angelegt wird. Gilt auch für den Titel in den Metadaten.</small></span></label>
          <template v-if="form.CleanFilenames">
            <label class="chk"><input v-model="form.CleanEmojis" type="checkbox" /><span>Emojis und Sonderzeichen entfernen<small>Zum Beispiel 🎬 ★ ™ ® ©.</small></span></label>
            <label class="chk"><input v-model="form.CleanPipes" type="checkbox" /><span>Senkrechte Striche (|) ersetzen<small>„Titel | Kanal“ wird zu „Titel - Kanal“.</small></span></label>
            <div class="field">
              <label>Zu entfernende Wörter und Phrasen (eine pro Zeile)</label>
              <textarea v-model="form.RemovePhrases" rows="8" data-testid="phrases"></textarea>
              <p class="muted">Groß-/Kleinschreibung ist egal, es werden nur ganze Wörter entfernt („HD“ trifft nicht „HDR“). Leere Klammern und doppelte Trennstriche räumt das Plugin selbst auf.</p>
            </div>
            <h3>Vorschau</h3>
            <div class="field"><input v-model="sample" type="text" data-testid="sample" /></div>
            <button class="btn sm" data-testid="preview-btn" @click="preview">Vorschau anzeigen</button>
            <p v-if="sampleResult" class="msg okm" data-testid="preview-result">{{ sampleResult }}</p>
            <p v-if="sampleError" class="msg err">{{ sampleError }}</p>
            <p class="muted">Die Vorschau nutzt die Einstellungen aus diesem Formular, auch wenn sie noch nicht gespeichert sind.</p>
          </template>
        </div>
      </details>

      <details class="acc">
        <summary>Download</summary>
        <div class="inner">
          <div class="row">
            <div class="field">
              <label>Maximale Videohöhe</label>
              <select v-model.number="form.MaxHeight">
                <option :value="360">360p</option><option :value="480">480p</option><option :value="720">720p</option>
                <option :value="1080">1080p</option><option :value="1440">1440p</option><option :value="2160">2160p (4K)</option>
              </select>
            </div>
            <div class="field"><label>Parallele Downloads (1–5)</label><input v-model.number="form.MaxParallel" type="number" min="1" max="5" /></div>
            <div class="field"><label>Max. Geschwindigkeit in MB/s (0 = unbegrenzt)</label><input v-model.number="form.LimitRateMBps" type="number" min="0" /></div>
          </div>
          <label class="chk"><input v-model="form.AllowPlaylists" type="checkbox" /><span>Playlists herunterladen<small>Sonst wird bei einer Playlist-URL nur das einzelne Video geladen.</small></span></label>
          <label class="chk"><input v-model="form.DownloadSubtitles" type="checkbox" /><span>Untertitel herunterladen (nur Video)<small>Werden in die mkv-Datei eingebettet, falls vorhanden.</small></span></label>
          <div v-if="form.DownloadSubtitles" class="field"><label>Untertitel-Sprachen (kommagetrennt, z. B. de,en)</label><input v-model="form.SubtitleLangs" type="text" /></div>
          <label class="chk"><input v-model="form.ScanAfterDownload" type="checkbox" /><span>Bibliothek nach dem Download scannen<small>Startet einen Jellyfin-Bibliotheksscan, sobald ein Download fertig ist.</small></span></label>
        </div>
      </details>

      <div class="foot">
        <span v-if="savedMsg" class="badge ok">Gespeichert ✓</span>
        <button class="btn save" :disabled="saving" data-testid="save-btn" @click="save">Speichern</button>
      </div>
    </template>
  </div>
</template>
