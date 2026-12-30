<template>
  <v-text-field
    :model-value="display"
    :label="label"
    placeholder="dd/MM/yyyy"
    prepend-inner-icon="mdi-calendar-outline"
    clearable
    hide-details="auto"
    v-bind="$attrs"
    @update:model-value="onInput"
    @blur="onBlur"
  />
</template>

<script setup>
import { computed, ref, watch } from 'vue'
// v-model is ISO date (yyyy-MM-dd) or empty — API expects ISO. Display/input is dd/MM/yyyy.
const props = defineProps({
  modelValue: { type: String, default: '' },
  label: { type: String, default: 'Ngày' },
})
const emit = defineEmits(['update:modelValue'])
const local = ref('')

function isoToVn(iso) {
  if (!iso) return ''
  const [y, m, d] = iso.split('-')
  return y && m && d ? `${d}/${m}/${y}` : iso
}
function vnToIso(vn) {
  const m = /^(\d{2})\/(\d{2})\/(\d{4})$/.exec((vn || '').trim())
  if (!m) return null
  const [, d, mo, y] = m
  const dt = new Date(Number(y), Number(mo) - 1, Number(d))
  if (dt.getFullYear() !== Number(y) || dt.getMonth() !== Number(mo) - 1 || dt.getDate() !== Number(d)) return null
  return `${y}-${mo}-${d}`
}
watch(() => props.modelValue, (v) => { local.value = isoToVn(v || '') }, { immediate: true })
const display = computed({ get: () => local.value, set: (v) => { local.value = v || '' } })
function onInput(v) {
  local.value = v || ''
  const iso = vnToIso(local.value)
  if (iso) emit('update:modelValue', iso)
  else if (!local.value) emit('update:modelValue', '')
}
function onBlur() {
  const iso = vnToIso(local.value)
  if (iso) { local.value = isoToVn(iso); emit('update:modelValue', iso) }
  else if (local.value) local.value = isoToVn(props.modelValue || '')
}
</script>
