<script setup>
import { ref, onMounted, onUnmounted } from 'vue'
import { api } from '../api'
import { fmtDate } from '../utils'

const jobs = ref([])
const history = ref([])
const error = ref('')
let timer = null
let lastFinished = -1

const stateLabel = { Queued: 'Wartet', Running: 'Läuft', Done: 'Fertig', Failed: 'Fehler', Cancelled: 'Abgebrochen' }
const stateClass = { Queued: '', Running: 'run', Done: 'ok', Failed: 'bad', Cancelled: 'warn' }

async function loadHistory() {
  try { history.value = (await api.history()) || [] } catch (e) { error.value = e.message }
}

async function tick() {
  try {
    jobs.value = (await api.jobs()) || []
    error.value = ''
    const finished = jobs.value.filter(j => ['Done', 'Failed', 'Cancelled'].includes(j.state)).length
    if (finished !== lastFinished) {
      lastFinished = finished
      await loadHistory()
    }
  } catch (e) {
    error.value = e.message
  }
  timer = setTimeout(tick, 2000)
}

async function cancel(id) {
  try { await api.cancel(id); await tick() } catch (e) { error.value = e.message }
}
async function remove(id) {
  try { await api.removeHistory(id); await loadHistory() } catch (e) { error.value = e.message }
}
async function clearAll() {
  if (!confirm('Gesamten Verlauf löschen? Heruntergeladene Dateien bleiben erhalten.')) return
  try { await api.clearHistory(); await loadHistory() } catch (e) { error.value = e.message }
}
async function again(h) {
  try {
    await api.download({ url: h.url, title: h.title, mode: h.mode, mediaType: h.mediaType, targetPath: '' })
    await tick()
  } catch (e) { error.value = e.message }
}

onMounted(() => { loadHistory(); tick() })
onUnmounted(() => clearTimeout(timer))
</script>

<template>
  <div>
    <p v-if="error" class="msg err">{{ error }}</p>

    <div class="card">
      <h2>Aktive Downloads</h2>
      <p class="muted">Laufende und wartende Downloads. Die Liste aktualisiert sich automatisch.</p>
      <div v-if="!jobs.length" class="empty" data-testid="no-jobs">Keine Downloads in der Warteschlange.</div>
      <div v-for="j in jobs" :key="j.id" class="job" data-testid="job">
        <div class="top">
          <div>
            <div class="name">{{ j.title }}</div>
            <div class="muted">{{ j.mode === 'audio' ? 'Audio' : 'Video' }}<span v-if="j.folder"> · {{ j.folder }}</span><span v-if="j.state === 'Running' && j.speed"> · {{ j.speed }}</span><span v-if="j.state === 'Running' && j.eta"> · noch {{ j.eta }}</span></div>
          </div>
          <div class="row" style="flex-wrap:nowrap;align-items:center">
            <span class="badge" :class="stateClass[j.state]">{{ stateLabel[j.state] || j.state }}</span>
            <button v-if="j.state === 'Queued' || j.state === 'Running'" class="btn sm danger" @click="cancel(j.id)">Abbrechen</button>
          </div>
        </div>
        <div v-if="j.state === 'Running'" class="bar"><div :style="{ width: Math.min(100, j.progress || 0) + '%' }"></div></div>
        <p v-if="j.error" class="msg err">{{ j.error }}</p>
      </div>
    </div>

    <div class="card">
      <div class="head">
        <h2 style="margin:0">Verlauf</h2>
        <button v-if="history.length" class="btn sm" @click="clearAll">Verlauf leeren</button>
      </div>
      <div v-if="!history.length" class="empty">Noch keine abgeschlossenen Downloads.</div>
      <div v-for="h in history" :key="h.id" class="job" data-testid="history">
        <div class="top">
          <div>
            <div class="name">{{ h.title }}</div>
            <div class="muted">{{ fmtDate(h.finished) }}<span v-if="h.mediaType"> · {{ h.mediaType }}</span> · {{ h.folder }}</div>
          </div>
          <div class="row" style="flex-wrap:nowrap;align-items:center">
            <span class="badge" :class="h.state === 'Done' ? 'ok' : 'bad'">{{ stateLabel[h.state] || h.state }}</span>
            <button class="btn sm" title="Erneut herunterladen" @click="again(h)">Erneut</button>
            <button class="btn icon" title="Aus Verlauf entfernen" @click="remove(h.id)">✕</button>
          </div>
        </div>
        <p v-if="h.error" class="msg err">{{ h.error }}</p>
      </div>
    </div>
  </div>
</template>
