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
      MaxHeight: c.MaxHeight ?? 1080,
      VideoCodec: c.VideoCodec || 'compat',
      VideoContainer: c.VideoContainer || 'mkv',
      AudioQuality: c.AudioQuality || 'best',
      AudioEmbedCover: c.AudioEmbedCover !== false,
      AudioCoverSquare: c.AudioCoverSquare !== false,
      SubtitleMode: c.SubtitleMode || 'embed',
      SubtitleAuto: !!c.SubtitleAuto,
      AllowPlaylists: !!c.AllowPlaylists,
      DownloadSubtitles: !!c.DownloadSubtitles,
      SubtitleLangs: c.SubtitleLangs || 'de,en',
      LimitRateMBps: c.LimitRateMBps || 0,
      MaxParallel: c.MaxParallel || 1,
      ScanAfterDownload: c.ScanAfterDownload !== false,
      RetryWithoutPostprocessing: c.RetryWithoutPostprocessing !== false,
      VerboseLog: !!c.VerboseLog,
      MinFreeSpaceMB: c.MinFreeSpaceMB ?? 1024,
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
      MaxHeight: Number.isFinite(Number(form.value.MaxHeight)) ? Number(form.value.MaxHeight) : 1080,
      LimitRateMBps: Math.max(0, Number(form.value.LimitRateMBps) || 0),
      MaxParallel: Math.min(5, Math.max(1, Number(form.value.MaxParallel) || 1)),
      MinFreeSpaceMB: Math.max(0, Number(form.value.MinFreeSpaceMB) || 0),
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
        <summary>Video: Auflösung und Qualität</summary>
        <div class="inner">
          <div class="row">
            <div class="field">
              <label>Maximale Auflösung</label>
              <select v-model.number="form.MaxHeight" data-testid="max-height">
                <option :value="0">Beste verfügbare</option>
                <option :value="360">360p</option><option :value="480">480p</option><option :value="720">720p</option>
                <option :value="1080">1080p (Full HD)</option><option :value="1440">1440p</option><option :value="2160">2160p (4K)</option>
              </select>
            </div>
            <div class="field">
              <label>Videocodec</label>
              <select v-model="form.VideoCodec" data-testid="video-codec">
                <option value="compat">Kompatibel (H.264 bevorzugt)</option>
                <option value="best">Beste Qualität (AV1/VP9 erlaubt)</option>
              </select>
            </div>
            <div class="field">
              <label>Container</label>
              <select v-model="form.VideoContainer" data-testid="video-container">
                <option value="mkv">mkv</option>
                <option value="mp4">mp4</option>
              </select>
            </div>
          </div>
          <p class="muted">Innerhalb der gewählten Auflösung nimmt das Plugin die beste Qualität. „Kompatibel“ bevorzugt H.264 mit AAC-Ton, das fast alle Geräte ohne Umwandlung abspielen, was auf Servern ohne Grafikkarte viel Rechenzeit spart. Höhere Auflösungen (ab 1440p) gibt es bei YouTube nur als VP9 oder AV1, dann wird trotzdem die höhere Auflösung gewählt.</p>
        </div>
      </details>

      <details class="acc">
        <summary>Audio (mp3)</summary>
        <div class="inner">
          <div class="field" style="max-width:320px">
            <label>Qualität</label>
            <select v-model="form.AudioQuality" data-testid="audio-quality">
              <option value="best">Beste (variable Bitrate)</option>
              <option value="320">320 kbit/s</option>
              <option value="256">256 kbit/s</option>
              <option value="192">192 kbit/s</option>
              <option value="128">128 kbit/s</option>
            </select>
          </div>
          <label class="chk"><input v-model="form.AudioEmbedCover" type="checkbox" data-testid="audio-cover" /><span>Thumbnail als Cover in die mp3-Datei einbetten<small>Das Bild erscheint in Jellyfin und auf Playern als Albumcover. Es wird keine separate Bilddatei angelegt.</small></span></label>
          <label v-if="form.AudioEmbedCover" class="chk"><input v-model="form.AudioCoverSquare" type="checkbox" data-testid="audio-square" /><span>Cover mittig auf 1:1 zuschneiden<small>Aus 16:9-Thumbnails wird ein quadratisches Cover.</small></span></label>
        </div>
      </details>

      <details class="acc">
        <summary>Untertitel</summary>
        <div class="inner">
          <label class="chk"><input v-model="form.DownloadSubtitles" type="checkbox" data-testid="subs-on" /><span>Untertitel herunterladen (nur Video)</span></label>
          <template v-if="form.DownloadSubtitles">
            <div class="row">
              <div class="field">
                <label>Sprachen (kommagetrennt, z. B. de,en)</label>
                <input v-model="form.SubtitleLangs" type="text" />
              </div>
              <div class="field">
                <label>Ablage</label>
                <select v-model="form.SubtitleMode" data-testid="subs-mode">
                  <option value="embed">In die Videodatei einbetten</option>
                  <option value="file">Als separate .srt-Datei</option>
                </select>
              </div>
            </div>
            <label class="chk"><input v-model="form.SubtitleAuto" type="checkbox" data-testid="subs-auto" /><span>Auch automatisch erzeugte Untertitel laden<small>Viele YouTube-Videos haben nur automatische Untertitel.</small></span></label>
            <p class="muted">Eine separate .srt-Datei (zum Beispiel „Titel.de.srt“) findet Jellyfin automatisch neben dem Video.</p>
          </template>
        </div>
      </details>

      <details class="acc">
        <summary>Download</summary>
        <div class="inner">
          <div class="row">
            <div class="field"><label>Parallele Downloads (1–5)</label><input v-model.number="form.MaxParallel" type="number" min="1" max="5" /></div>
            <div class="field"><label>Max. Geschwindigkeit in MB/s (0 = unbegrenzt)</label><input v-model.number="form.LimitRateMBps" type="number" min="0" /></div>
            <div class="field"><label>Mindestens frei im Zielordner in MB (0 = nicht prüfen)</label><input v-model.number="form.MinFreeSpaceMB" type="number" min="0" data-testid="min-free" /></div>
          </div>
          <label class="chk"><input v-model="form.AllowPlaylists" type="checkbox" /><span>Playlists herunterladen<small>Sonst wird bei einer Playlist-URL nur das einzelne Video geladen.</small></span></label>
          <label class="chk"><input v-model="form.ScanAfterDownload" type="checkbox" /><span>Bibliothek nach dem Download scannen<small>Startet einen Jellyfin-Bibliotheksscan, sobald ein Download fertig ist.</small></span></label>
        </div>
      </details>

      <details class="acc">
        <summary>Fehlerbehandlung</summary>
        <div class="inner">
          <label class="chk"><input v-model="form.RetryWithoutPostprocessing" type="checkbox" data-testid="retry" /><span>Bei Fehler in der Nachbearbeitung noch einmal ohne Extras versuchen<small>Scheitert ffmpeg beim Einbetten von Metadaten, Thumbnail oder Untertiteln, wird das Video trotzdem gespeichert, nur ohne diese Extras.</small></span></label>
          <label class="chk"><input v-model="form.VerboseLog" type="checkbox" data-testid="verbose" /><span>Ausführliche Protokollierung (yt-dlp -v)<small>Zeigt bei Fehlern im Reiter Logs die genauen ffmpeg-Meldungen. Nur zur Fehlersuche einschalten.</small></span></label>
        </div>
      </details>

      <div class="foot">
        <span v-if="savedMsg" class="badge ok">Gespeichert ✓</span>
        <button class="btn save" :disabled="saving" data-testid="save-btn" @click="save">Speichern</button>
      </div>
    </template>
  </div>
</template>
