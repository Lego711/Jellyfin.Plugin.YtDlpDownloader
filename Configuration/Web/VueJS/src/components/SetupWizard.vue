<script setup>
import { ref, computed, watch } from 'vue'
import { api } from '../api'
import ToolsPanel from './ToolsPanel.vue'
import PathPicker from './PathPicker.vue'
import { PRESET_TYPES } from '../presets'

const props = defineProps({
  open: Boolean,
  config: { type: Object, default: null },
  libraries: { type: Array, default: () => [] }
})
const emit = defineEmits(['close'])

const step = ref(0)
const path = ref('')
const useTypes = ref(true)
const saving = ref(false)
const error = ref('')
const total = 5

watch(() => props.open, v => {
  if (v) {
    step.value = 0
    error.value = ''
    path.value = props.config?.DownloadPath || ''
    useTypes.value = (props.config?.MediaTypes ?? PRESET_TYPES) !== ''
  }
})

const isLast = computed(() => step.value === total - 1)

async function finish(skipped) {
  saving.value = true
  error.value = ''
  try {
    const patch = { WizardCompleted: true }
    if (!skipped) {
      patch.DownloadPath = path.value.trim() || props.config?.DownloadPath
      patch.MediaTypes = useTypes.value ? (props.config?.MediaTypes || PRESET_TYPES) : ''
    }
    await api.saveConfig(patch)
    emit('close', { skipped })
  } catch (e) {
    error.value = e.message
  }
  saving.value = false
}
</script>

<template>
  <Teleport to="body">
    <div v-if="open" class="ytd-modal" data-testid="wizard">
      <div class="win">
        <header>
          <span>🧙 Einrichtungs-Assistent</span>
          <button class="btn icon" title="Schließen" @click="finish(true)">✕</button>
        </header>

        <div class="content">
          <div class="dots"><i v-for="n in total" :key="n" :class="{ on: n - 1 <= step }"></i></div>

          <div v-if="step === 0">
            <h3>Willkommen</h3>
            <p>Dieses Plugin lädt Videos und Audio per URL oder Suche mit yt-dlp herunter und legt sie direkt in deine Jellyfin-Bibliotheken.</p>
            <p>Der Assistent führt dich in vier kurzen Schritten durch die Einrichtung.</p>
            <p class="msg info">Hinweis: Dieses Plugin ist „vibe-coded“ (von Claude geschrieben) und nicht für den Produktiveinsatz gedacht.</p>
          </div>

          <div v-else-if="step === 1">
            <h3>Tools installieren</h3>
            <p class="muted">yt-dlp lädt die Videos, deno löst die YouTube-Abfragen, ffmpeg setzt Video und Ton zusammen (das von Jellyfin reicht meist).</p>
            <ToolsPanel :show-ffmpeg="false" />
          </div>

          <div v-else-if="step === 2">
            <h3>Standard-Zielordner</h3>
            <p class="muted">Wähle einen Ordner einer bestehenden Bibliothek oder gib einen eigenen Pfad ein. Jellyfin muss dort schreiben dürfen.</p>
            <PathPicker v-model="path" :libraries="libraries" />
          </div>

          <div v-else-if="step === 3">
            <h3>Medientypen</h3>
            <p class="muted">Mit Medientypen sortiert das Plugin Downloads automatisch in Unterordner (zum Beispiel Filme, Serien, Konzerte).</p>
            <label class="chk"><input v-model="useTypes" type="checkbox" data-testid="wiz-types" /><span>Medientypen mit Unterordnern verwenden<small>Du kannst die Liste später unter Einstellungen → Medientypen anpassen.</small></span></label>
          </div>

          <div v-else>
            <h3>Fertig</h3>
            <p>Zielordner: <strong>{{ path || '(Standard)' }}</strong></p>
            <p>Medientypen: <strong>{{ useTypes ? 'aktiv' : 'aus' }}</strong></p>
            <p>Jetzt kannst du im Tab „Suche“ loslegen. Den Assistenten findest du jederzeit oben rechts wieder.</p>
          </div>

          <p v-if="error" class="msg err">{{ error }}</p>
        </div>

        <footer>
          <button class="btn" :disabled="saving" @click="finish(true)">Überspringen</button>
          <div style="display:flex;gap:.6rem">
            <button class="btn" :disabled="step === 0 || saving" @click="step--">Zurück</button>
            <button v-if="!isLast" class="btn primary" data-testid="wiz-next" @click="step++">Weiter</button>
            <button v-else class="btn save" :disabled="saving" data-testid="wiz-finish" @click="finish(false)">Fertig</button>
          </div>
        </footer>
      </div>
    </div>
  </Teleport>
</template>
