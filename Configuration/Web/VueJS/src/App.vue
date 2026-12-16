<script setup>
import { ref, onMounted } from 'vue'
import { api } from './api'
import SearchTab from './components/SearchTab.vue'
import DownloadsTab from './components/DownloadsTab.vue'
import SettingsTab from './components/SettingsTab.vue'
import LogsTab from './components/LogsTab.vue'
import SetupWizard from './components/SetupWizard.vue'

const tab = ref('search')
const config = ref(null)
const types = ref([])
const libraries = ref([])
const wizard = ref(false)
const error = ref('')

async function loadTypes() {
  try { types.value = (await api.types()) || [] } catch { types.value = [] }
}

async function loadConfig() {
  config.value = await api.getConfig()
}

async function init() {
  try {
    await loadConfig()
    if (!config.value.WizardCompleted) wizard.value = true
  } catch (e) {
    error.value = e.message
  }
  try { libraries.value = await api.libraries() } catch { libraries.value = [] }
  loadTypes()
}

async function onWizardClose() {
  wizard.value = false
  try { await loadConfig() } catch { /* ignorieren */ }
  loadTypes()
}

async function onSaved() {
  await loadTypes()
  try { await loadConfig() } catch { /* ignorieren */ }
}

onMounted(init)
</script>

<template>
  <div class="ytd">
    <div class="head">
      <h1>yt-dlp Downloader</h1>
      <button class="btn sm" data-testid="wizard-btn" @click="wizard = true">🧙 Einrichtungs-Assistent</button>
    </div>
    <div class="banner">Vibe-coded mit Claude (Sonnet 5.5) – nicht für den Produktiveinsatz gedacht.</div>
    <p v-if="error" class="msg err">{{ error }}</p>

    <div class="tabs">
      <button class="tab" :class="{ on: tab === 'search' }" @click="tab = 'search'">Suche</button>
      <button class="tab" :class="{ on: tab === 'downloads' }" data-testid="tab-downloads" @click="tab = 'downloads'">Downloads</button>
      <button class="tab" :class="{ on: tab === 'settings' }" data-testid="tab-settings" @click="tab = 'settings'">Einstellungen</button>
      <button class="tab" :class="{ on: tab === 'logs' }" data-testid="tab-logs" @click="tab = 'logs'">Logs</button>
    </div>

    <SearchTab v-if="tab === 'search'" :types="types" :libraries="libraries" @go="tab = $event" />
    <DownloadsTab v-else-if="tab === 'downloads'" />
    <SettingsTab v-else-if="tab === 'settings'" :libraries="libraries" @saved="onSaved" />
    <LogsTab v-else />

    <SetupWizard :open="wizard" :config="config" :libraries="libraries" @close="onWizardClose" />
  </div>
</template>
