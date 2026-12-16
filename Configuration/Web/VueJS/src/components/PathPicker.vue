<script setup>
import { ref } from 'vue'
import { api } from '../api'

const model = defineModel({ type: String, default: '' })
defineProps({ libraries: { type: Array, default: () => [] } })

const pick = ref('')
const result = ref(null)
const checking = ref(false)

function onPick() {
  if (pick.value) model.value = pick.value
  result.value = null
}

async function test() {
  checking.value = true
  result.value = null
  try {
    result.value = await api.checkPath(model.value)
  } catch (e) {
    result.value = { ok: false, message: e.message }
  }
  checking.value = false
}
</script>

<template>
  <div>
    <div class="field">
      <label>Aus Bibliothek wählen</label>
      <select v-model="pick" data-testid="lib-pick" @change="onPick">
        <option value="">– Bibliothek wählen –</option>
        <option v-for="l in libraries" :key="l.path" :value="l.path">{{ l.label }}</option>
      </select>
    </div>
    <div class="field">
      <label>Pfad (absolut, z. B. /media/youtube)</label>
      <input v-model="model" type="text" data-testid="path-input" />
    </div>
    <button class="btn sm" :disabled="checking || !model" @click="test">Schreibrechte prüfen</button>
    <p v-if="result" class="msg" :class="result.ok ? 'okm' : 'err'">{{ result.message }}</p>
  </div>
</template>
