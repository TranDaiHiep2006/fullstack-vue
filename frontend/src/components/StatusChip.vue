<template><v-chip size="small" :color="map[status]?.c||'grey'" variant="tonal">{{map[status]?.t||status}}</v-chip></template>
<script setup>defineProps({status:String})
const map={Available:{c:'success',t:'Còn sách'},Borrowed:{c:'primary',t:'Đã mượn'},Reserved:{c:'warning',t:'Đã đặt trước'},Repair:{c:'warning',t:'Đang sửa'},Lost:{c:'error',t:'Đã mất'},Damaged:{c:'error',t:'Hư hỏng'},Withdrawn:{c:'grey',t:'Đã rút khỏi kệ'}}
</script>
