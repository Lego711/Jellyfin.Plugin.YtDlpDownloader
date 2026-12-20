<script setup>
import { ref, watch } from 'vue'
import { api } from '../api'
import { resolveTarget } from '../utils'
import DownloadOptions from './DownloadOptions.vue'

const props = defineProps({
  open: Boolean,
  sub: { type: Object, default: null },
  types: { type: Array, default: () => [] },
  libraries: { type: Array, default: () => [] }
})
const emit = defineEmits(['close', 'saved'])

const form = ref(null)
const opts = ref(null)
const saving = ref(false)
const error = ref('')

watch(() => props.open, v => {
  if (!v) return
  error.value = ''
  const s = props.sub
  form.value = {
    id: s?.id || null,
    name: s?.name || '',
    url: s?.url || '',
    enabled: s ? !!s.enabled : true,
    initialCount: s?.initialCount ?? 0,
    maxPerRun: s?.maxPerRun ?? 5,
    minDurationMinutes: s?.minDurationMinutes ?? 0,
    titleContains: s?.titleContains || '',
    titleExcludes: s?.titleExcludes || ''
  }
  const target = s?.targetPath || ''
  const isLib = props.libraries.some(l => l.path === target)
  opts.value = {
    mode: s?.mode || 'video',
    mediaType: s?.mediaType || '',
    subFolder: s?.subFolder || '',
    targetSel: !target ? '' : isLib ? target : '__custom',
    customPath: !target || isLib ? '' : target
  }
})

async function save() {
  error.value = ''
  if (!/^https?:\/\//i.test(form.value.url.trim())) {
    error.value = 'Bitte eine gültige URL (http/https) eines Kanals oder einer Playlist angeben.'
    return
  }
  saving.value = true
  try {
    await api.saveSubscription({
      id: form.value.id,
      name: form.value.name,
      url: form.value.url.trim(),
      mode: opts.value.mode,
      mediaType: opts.value.mediaType,
      subFolder: opts.value.subFolder,
      targetPath: resolveTarget(opts.value),
      enabled: form.value.enabled,
      initialCount: Number(form.value.initialCount) || 0,
      maxPerRun: Number(form.value.maxPerRun) || 5,
      minDurationMinutes: Number(form.value.minDurationMinutes) || 0,
      titleContains: form.value.titleContains,
      titleExcludes: form.value.titleExcludes
    })
    emit('saved')
  } catch (e) {
    error.value = e.message
  }
  saving.value = false
}
</script>

<template>
  <Teleport to="body">
    <div v-if="open && form" class="ytd-modal" data-testid="sub-dialog">
      <div class="win">
        <header>
          <span>{{ form.id ? 'Abo bearbeiten' : 'Abo hinzufügen' }}</span>
          <button class="btn icon" title="Schließen" @click="emit('close')">✕</button>
        </header>
        <div class="content">
          <div class="field">
            <label>URL des Kanals oder der Playlist</label>
            <input v-model="form.url" type="text" data-testid="sub-url" placeholder="https://www.youtube.com/@kanalname" />
            <p class="muted">Bei YouTube-Kanälen werden die Videos des Reiters „Videos“ beobachtet.</p>
          </div>
          <div class="field">
            <label>Name (optional)</label>
            <input v-model="form.name" type="text" />
          </div>

          <h3>Speichern unter</h3>
          <DownloadOptions v-model="opts" :types="types" :libraries="libraries" />

          <h3>Prüfen und filtern</h3>
          <div class="row">
            <div class="field"><label>Beim ersten Prüfen die letzten … laden</label><input v-model.number="form.initialCount" type="number" min="0" max="50" /></div>
            <div class="field"><label>Höchstens … neue Videos pro Prüfung</label><input v-model.number="form.maxPerRun" type="number" min="1" max="50" /></div>
            <div class="field"><label>Mindestlänge in Minuten</label><input v-model.number="form.minDurationMinutes" type="number" min="0" max="600" /></div>
          </div>
          <p class="muted">Mit 0 beim ersten Prüfen wird nur geladen, was ab jetzt neu erscheint. Eine Mindestlänge von 2 schließt Shorts aus.</p>
          <div class="row">
            <div class="field"><label>Titel enthält (eines davon, kommagetrennt)</label><input v-model="form.titleContains" type="text" /></div>
            <div class="field"><label>Titel enthält nicht (kommagetrennt)</label><input v-model="form.titleExcludes" type="text" /></div>
          </div>
          <label class="chk"><input v-model="form.enabled" type="checkbox" /><span>Abo ist aktiv</span></label>

          <p v-if="error" class="msg err" data-testid="sub-error">{{ error }}</p>
        </div>
        <footer>
          <button class="btn" @click="emit('close')">Abbrechen</button>
          <button class="btn save" :disabled="saving" data-testid="sub-save" @click="save">Speichern</button>
        </footer>
      </div>
    </div>
  </Teleport>
</template>
