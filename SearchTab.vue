<script setup>
import { ref, computed } from 'vue'
import { api } from '../api'
import { resolveTarget, fmtDuration } from '../utils'
import DownloadOptions from './DownloadOptions.vue'

const props = defineProps({
  types: { type: Array, default: () => [] },
  libraries: { type: Array, default: () => [] }
})
const emit = defineEmits(['go'])

const q = ref('')
const limit = ref(10)
const loading = ref(false)
const error = ref('')
const notice = ref('')
const results = ref([])
const selected = ref([])
const searched = ref(false)
const opts = ref({ mode: 'video', mediaType: '', subFolder: '', targetSel: '', customPath: '' })

const isUrl = computed(() => /^https?:\/\//i.test(q.value.trim()))

async function search() {
  const term = q.value.trim()
  if (!term) return
  loading.value = true
  error.value = ''
  notice.value = ''
  selected.value = []
  try {
    results.value = (await api.search(term, limit.value)) || []
    searched.value = true
  } catch (e) {
    error.value = e.message
    results.value = []
  }
  loading.value = false
}

async function enqueue(items) {
  error.value = ''
  notice.value = ''
  let ok = 0
  for (const it of items) {
    try {
      await api.download({
        url: it.url,
        title: it.title,
        mode: opts.value.mode,
        mediaType: opts.value.mediaType,
        subFolder: opts.value.subFolder,
        targetPath: resolveTarget(opts.value)
      })
      ok++
    } catch (e) {
      error.value = e.message
      break
    }
  }
  if (ok) notice.value = `${ok} Download${ok === 1 ? '' : 's'} zur Warteschlange hinzugefügt.`
}

function toggle(url) {
  selected.value = selected.value.includes(url) ? selected.value.filter(u => u !== url) : [...selected.value, url]
}
function selectAll() {
  selected.value = selected.value.length === results.value.length ? [] : results.value.map(r => r.url)
}
const selectedItems = computed(() => results.value.filter(r => selected.value.includes(r.url)))
</script>

<template>
  <div>
    <div class="card">
      <h2>Suche</h2>
      <div class="row">
        <div class="field" style="flex:3 1 280px">
          <label>Suchbegriff (YouTube) oder URL (Video, Playlist, andere Seite)</label>
          <input v-model="q" type="text" data-testid="search-input" placeholder="z. B. Dokumentation oder https://www.youtube.com/watch?v=…" @keyup.enter="search" />
        </div>
        <div v-if="!isUrl" class="field" style="flex:0 1 120px">
          <label>Treffer</label>
          <select v-model.number="limit">
            <option :value="10">10</option><option :value="20">20</option><option :value="30">30</option>
          </select>
        </div>
      </div>
      <button class="btn primary" :disabled="loading || !q.trim()" data-testid="search-btn" @click="search">
        <span v-if="loading" class="spin"></span> {{ isUrl ? 'URL laden' : 'Suche starten' }}
      </button>
    </div>

    <div class="card">
      <h2>Download-Optionen</h2>
      <DownloadOptions v-model="opts" :types="types" :libraries="libraries" />
    </div>

    <p v-if="error" class="msg err" data-testid="search-error">{{ error }}</p>
    <p v-if="notice" class="msg okm">{{ notice }} <a href="#" style="color:inherit;text-decoration:underline" @click.prevent="emit('go', 'downloads')">Zu den Downloads</a></p>

    <div v-if="searched" class="card">
      <div class="head">
        <h2 style="margin:0">Ergebnisse ({{ results.length }})</h2>
        <div v-if="results.length" class="row">
          <button class="btn sm" @click="selectAll">{{ selected.length === results.length ? 'Auswahl aufheben' : 'Alle auswählen' }}</button>
          <button class="btn sm primary" :disabled="!selected.length" @click="enqueue(selectedItems)">Auswahl herunterladen ({{ selected.length }})</button>
        </div>
      </div>
      <div v-if="!results.length" class="empty">Keine Treffer.</div>
      <div v-for="r in results" :key="r.url" class="res" data-testid="result">
        <input type="checkbox" :checked="selected.includes(r.url)" @change="toggle(r.url)" />
        <img v-if="r.thumbnail" class="thumb" :src="r.thumbnail" referrerpolicy="no-referrer" loading="lazy" alt="" @error="$event.target.style.visibility = 'hidden'" />
        <div v-else class="thumb"></div>
        <div class="body">
          <div class="title">{{ r.title }}</div>
          <div class="muted">{{ [r.channel, fmtDuration(r.duration), r.site].filter(Boolean).join(' | ') }}</div>
          <span v-if="r.downloaded" class="badge ok">bereits geladen</span>
        </div>
        <div class="acts">
          <button class="btn icon" title="Herunterladen" data-testid="dl-btn" @click="enqueue([r])">⬇</button>
          <a class="btn icon" title="Im Browser öffnen" :href="r.url" target="_blank" rel="noopener noreferrer" style="text-decoration:none">↗</a>
        </div>
      </div>
    </div>
  </div>
</template>
