<script setup>
import { ref, onMounted, onUnmounted } from 'vue'
import { api } from '../api'
import { fmtDate } from '../utils'
import SubscriptionDialog from './SubscriptionDialog.vue'

defineProps({
  types: { type: Array, default: () => [] },
  libraries: { type: Array, default: () => [] }
})

const items = ref([])
const checking = ref(false)
const loading = ref(true)
const error = ref('')
const dialog = ref(false)
const editing = ref(null)
let timer = null

async function load() {
  try {
    const d = await api.subscriptions()
    items.value = d?.items || []
    checking.value = !!d?.checking
    error.value = ''
  } catch (e) {
    error.value = e.message
  }
  loading.value = false
  clearTimeout(timer)
  if (checking.value) timer = setTimeout(load, 2000)
}

function add() { editing.value = null; dialog.value = true }
function edit(s) { editing.value = s; dialog.value = true }

async function onSaved() {
  dialog.value = false
  await load()
}

function payload(s, patch = {}) {
  return {
    id: s.id, name: s.name, url: s.url, mode: s.mode, mediaType: s.mediaType, subFolder: s.subFolder,
    targetPath: s.targetPath, enabled: s.enabled, initialCount: s.initialCount, maxPerRun: s.maxPerRun,
    minDurationMinutes: s.minDurationMinutes, titleContains: s.titleContains, titleExcludes: s.titleExcludes,
    ...patch
  }
}

async function toggle(s) {
  try { await api.saveSubscription(payload(s, { enabled: !s.enabled })); await load() } catch (e) { error.value = e.message }
}

async function remove(s) {
  if (!confirm(`Abo „${s.name}“ löschen? Bereits geladene Videos bleiben erhalten.`)) return
  try { await api.deleteSubscription(s.id); await load() } catch (e) { error.value = e.message }
}

async function check(id) {
  error.value = ''
  try {
    await api.checkSubscriptions(id)
    checking.value = true
    setTimeout(load, 600)
  } catch (e) {
    error.value = e.message
  }
}

onMounted(load)
onUnmounted(() => clearTimeout(timer))
</script>

<template>
  <div>
    <div class="card">
      <div class="head">
        <div>
          <h2 style="margin:0">Abos</h2>
          <p class="muted">Kanäle und Playlists, deren neue Videos automatisch geladen werden. Geprüft wird alle 6 Stunden (Dashboard → Geplante Aufgaben).</p>
        </div>
        <div class="row" style="align-items:center">
          <button class="btn primary" data-testid="sub-add" @click="add">+ Abo hinzufügen</button>
          <button class="btn" :disabled="checking || !items.length" data-testid="sub-check-all" @click="check()">
            <span v-if="checking" class="spin"></span> Alle jetzt prüfen
          </button>
        </div>
      </div>
      <p v-if="error" class="msg err">{{ error }}</p>
      <div v-if="loading" class="empty"><span class="spin"></span></div>
      <div v-else-if="!items.length" class="empty" data-testid="no-subs">Noch keine Abos. Lege ein Abo für einen YouTube-Kanal oder eine Playlist an.</div>

      <div v-for="s in items" :key="s.id" class="job" data-testid="sub">
        <div class="top">
          <div style="min-width:0">
            <div class="name">{{ s.name }} <span v-if="!s.enabled" class="badge warn">pausiert</span></div>
            <div class="muted" style="overflow-wrap:anywhere">{{ s.url }}</div>
            <div class="muted">
              {{ s.mode === 'audio' ? 'Audio' : 'Video' }}<span v-if="s.mediaType"> · {{ s.mediaType }}</span><span v-if="s.subFolder"> · {{ s.subFolder }}</span>
              · max. {{ s.maxPerRun }} pro Prüfung
            </div>
            <div class="muted">
              <template v-if="s.lastCheck">Zuletzt geprüft: {{ fmtDate(s.lastCheck) }} – {{ s.lastResult }}</template>
              <template v-else>Noch nicht geprüft<span v-if="s.lastResult"> – {{ s.lastResult }}</span></template>
            </div>
          </div>
          <div class="row" style="flex-wrap:nowrap;align-items:center;flex:none">
            <button class="btn sm" :disabled="checking" @click="check(s.id)">Jetzt prüfen</button>
            <button class="btn sm" @click="toggle(s)">{{ s.enabled ? 'Pausieren' : 'Aktivieren' }}</button>
            <button class="btn sm" data-testid="sub-edit" @click="edit(s)">Bearbeiten</button>
            <button class="btn icon" title="Löschen" @click="remove(s)">✕</button>
          </div>
        </div>
      </div>
    </div>

    <SubscriptionDialog :open="dialog" :sub="editing" :types="types" :libraries="libraries" @close="dialog = false" @saved="onSaved" />
  </div>
</template>
