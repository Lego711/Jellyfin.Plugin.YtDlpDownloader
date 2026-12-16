<script setup>
const o = defineModel({ type: Object, required: true })
defineProps({
  types: { type: Array, default: () => [] },
  libraries: { type: Array, default: () => [] }
})
</script>

<template>
  <div>
    <div class="row">
      <div class="field">
        <label>Format</label>
        <select v-model="o.mode">
          <option value="video">Video (mkv)</option>
          <option value="audio">Nur Audio (mp3)</option>
        </select>
      </div>
      <div class="field">
        <label>Medientyp (bestimmt den Ordner)</label>
        <select v-model="o.mediaType" data-testid="opt-type">
          <option value="">Kein Typ</option>
          <option v-for="t in types" :key="t" :value="t">{{ t }}</option>
        </select>
      </div>
      <div class="field">
        <label>Unterordner (optional, z. B. Serienname/Staffel 01)</label>
        <input v-model="o.subFolder" type="text" />
      </div>
    </div>
    <div class="row">
      <div class="field">
        <label>Zielordner</label>
        <select v-model="o.targetSel" data-testid="opt-target">
          <option value="">Standard (aus den Einstellungen)</option>
          <option v-for="l in libraries" :key="l.path" :value="l.path">{{ l.label }}</option>
          <option value="__custom">Eigener Pfad …</option>
        </select>
      </div>
      <div v-if="o.targetSel === '__custom'" class="field">
        <label>Eigener Pfad</label>
        <input v-model="o.customPath" type="text" placeholder="/media/youtube" />
      </div>
    </div>
  </div>
</template>
