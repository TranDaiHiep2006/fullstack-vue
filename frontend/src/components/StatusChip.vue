<template>
  <v-chip :color="color" variant="tonal" size="small">{{ label }}</v-chip>
</template>

<script setup>
import { computed } from 'vue'
import { loanStatusLabel, loanStatusColor, fineStatusLabel, fineStatusColor, reservationStatusLabel, reservationStatusColor } from '../api/http'

const props = defineProps({ status: { type: String, default: '' } })

const copyMap = {
  Available: { c: 'success', t: 'Còn sách' },
  Borrowed: { c: 'primary', t: 'Đã mượn' },
  Reserved: { c: 'warning', t: 'Đã đặt trước' },
  Repair: { c: 'warning', t: 'Đang sửa' },
  Lost: { c: 'error', t: 'Đã mất' },
  Damaged: { c: 'error', t: 'Hư hỏng' },
  Withdrawn: { c: 'grey', t: 'Đã rút khỏi kệ' },
}

const label = computed(() =>
  copyMap[props.status]?.t || loanStatusLabel[props.status] || fineStatusLabel[props.status] || reservationStatusLabel[props.status] || props.status,
)
const color = computed(() =>
  copyMap[props.status]?.c || loanStatusColor[props.status] || fineStatusColor[props.status] || reservationStatusColor[props.status] || 'grey',
)
</script>
