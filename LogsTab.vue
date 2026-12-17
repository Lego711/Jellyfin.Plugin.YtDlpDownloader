<script setup>
import { ref, computed, onMounted, onUnmounted } from 'vue'
import { api } from '../api'

const lines = ref([])
const error = ref('')
const filter = ref('')
const auto = ref(true)
const copied = ref(false)
let timer = null

async function load() {
  try {
    lines.value = (await api.log(500)) || []
    error.value = ''
  } catch (e) {
    error.value = e.message
  }
  clearTimeout(timer)
  if (auto.value) timer = setTimeout(load, 3000)
}

const shown = computed(() => {
  const f = filter.value.trim().toLowerCase()
  return lines.value.filter(l => !f || l.message.toLowerCase().includes(f) || l.level.toLowerCase().includes(f))
})

function fmt(l) {
  const t = new Date(l.time)
  return `${isNaN(t) ? '' : t.toLocaleTimeString('de-DE')} [${l.level}] ${l.message}`
}

async function copy() {
  try {
    await navigator.clipboard.writeText(shown.value.map(fmt).join('\n'))
    copied.value = true
    setTimeout(() => (copied.value = false), 1500)
  } catch { /* Zwischenablage nicht verfügbar */ }
}

async function clear() {
  try { await api.clearLog(); await load() } catch (e) { error.value = e.message }
}

function toggleAuto() { auto.value ? load() : clearTimeout(timer) }

onMounted(load)
onUnmounted(() => clearTimeout(timer))
</script>

<template>
  <div class="card">
    <div class="head">
      <h2 style="margin:0">Logs</h2>
      <div class="row" style="align-items:center">
        <label class="chk" style="margin:0"><input v-model="auto" type="checkbox" @change="toggleAuto" /> automatisch aktualisieren</label>
        <button class="btn sm" @click="load">Aktualisieren</button>
        <button class="btn sm" @click="copy">{{ copied ? 'Kopiert ✓' : 'Kopieren' }}</button>
        <button class="btn sm danger" @click="clear">Leeren</button>
      </div>
    </div>
    <div class="field"><input v-model="filter" type="text" placeholder="Filtern …" /></div>
    <p v-if="error" class="msg err">{{ error }}</p>
    <div class="logbox" data-testid="logbox">
      <div v-if="!shown.length" class="muted">Keine Einträge.</div>
      <div v-for="(l, i) in shown" :key="i" :class="l.level">{{ fmt(l) }}</div>
    </div>
    <p class="muted">Zeigt die Meldungen dieses Plugins seit dem letzten Serverstart (maximal 1000 Zeilen).</p>
  </div>
</template>
