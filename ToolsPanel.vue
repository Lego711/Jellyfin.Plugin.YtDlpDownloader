<script setup>
import { ref, onMounted, onUnmounted } from 'vue'
import { api } from '../api'

const props = defineProps({ showFfmpeg: { type: Boolean, default: true } })
const emit = defineEmits(['changed'])

const state = ref({ busy: false, message: '', tools: [] })
const loading = ref(true)
const error = ref('')
let timer = null
let wasBusy = false

async function load(refresh = false) {
  try {
    state.value = await api.tools(refresh)
    error.value = ''
    if (wasBusy && !state.value.busy) emit('changed')
    wasBusy = !!state.value.busy
  } catch (e) {
    error.value = e.message
  }
  loading.value = false
  clearTimeout(timer)
  if (state.value.busy) timer = setTimeout(() => load(false), 2000)
}

async function start(tools, onlyOutdated = false) {
  error.value = ''
  try {
    await api.updateTools(tools, onlyOutdated)
  } catch (e) {
    error.value = e.message
    return
  }
  wasBusy = true
  setTimeout(() => load(false), 600)
}

onMounted(() => load(false))
onUnmounted(() => clearTimeout(timer))
defineExpose({ load })
</script>

<template>
  <div>
    <div v-if="loading" class="muted"><span class="spin"></span> Lade Tool-Status …</div>
    <table v-else class="tbl" data-testid="tools-table">
      <thead><tr><th>Tool</th><th>Installiert</th><th>Neueste</th><th></th></tr></thead>
      <tbody>
        <tr v-for="t in state.tools" :key="t.name">
          <td><strong>{{ t.name }}</strong><div class="muted">{{ t.path }}<span v-if="t.managed"> · vom Plugin</span></div></td>
          <td>{{ t.installed || 'nicht gefunden' }}</td>
          <td>{{ t.latest || '–' }}</td>
          <td>
            <span v-if="!t.installed && t.name !== 'ffmpeg'" class="badge bad">fehlt</span>
            <span v-else-if="t.updateAvailable" class="badge warn">Update</span>
            <span v-else-if="t.installed" class="badge ok">OK</span>
          </td>
        </tr>
      </tbody>
    </table>

    <p v-if="state.message" class="msg info" data-testid="tools-msg">
      <span v-if="state.busy" class="spin"></span> {{ state.message }}
    </p>
    <p v-if="error" class="msg err">{{ error }}</p>

    <div class="row" style="margin-top:.6rem">
      <button class="btn" :disabled="state.busy" @click="load(true)">Auf Updates prüfen</button>
      <button class="btn primary" :disabled="state.busy" data-testid="btn-install" @click="start(['yt-dlp', 'deno'], false)">
        yt-dlp + deno installieren/aktualisieren
      </button>
      <button v-if="props.showFfmpeg" class="btn" :disabled="state.busy" @click="start(['ffmpeg'], false)">ffmpeg herunterladen (optional)</button>
    </div>
    <p class="muted">Ohne eigenes ffmpeg wird das ffmpeg von Jellyfin benutzt. Der ffmpeg-Download braucht <code>xz-utils</code> im Container.</p>
  </div>
</template>
