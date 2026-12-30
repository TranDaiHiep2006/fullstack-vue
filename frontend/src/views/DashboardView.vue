<template><div><h1 class="page-title mb-1">Bảng điều khiển</h1><div class="meta mb-4">Số liệu thật từ cơ sở dữ liệu — chỉ Thủ thư/Quản trị</div>
<v-alert v-if="error" type="error" variant="tonal" class="mb-4">{{error}}</v-alert>
<v-skeleton-loader v-if="loading" type="card"/>
<v-row v-else-if="d"><v-col cols="6" md="3" v-for="c in cards" :key="c.t"><v-card elevation="0" class="pa-5"><div class="meta d-flex align-center ga-2"><v-icon :color="c.color">{{c.icon}}</v-icon>{{c.t}}</div><div class="text-h5 font-weight-bold mt-2">{{c.v}}</div></v-card></v-col></v-row>
</div></template>
<script setup>
import {ref,computed,onMounted} from 'vue'; import {api,errMsg,fmtMoney} from '../api/http'
const d=ref(null),loading=ref(true),error=ref('')
const cards=computed(()=> d.value?[{t:'Đầu sách',v:d.value.TotalTitles,icon:'mdi-bookshelf',color:'success'},{t:'Bản sao vật lý',v:d.value.TotalCopies,icon:'mdi-book-multiple',color:'primary'},{t:'Còn trên kệ',v:d.value.AvailableCopies,icon:'mdi-check-circle',color:'success'},{t:'Đang mượn / chờ lấy',v:d.value.ActiveLoans,icon:'mdi-book-open',color:'primary'},{t:'Chờ duyệt',v:d.value.PendingApprovals,icon:'mdi-clock-outline',color:'warning'},{t:'Quá hạn',v:d.value.OverdueLoans,icon:'mdi-alert',color:'error'},{t:'Phạt chưa đóng',v:d.value.UnpaidFines+' khoản • '+fmtMoney(d.value.UnpaidFineAmount),icon:'mdi-cash',color:'error'},{t:'Bạn đọc & danh mục',v:d.value.TotalUsers+' • '+d.value.TotalCategories,icon:'mdi-account-group',color:'secondary'}]:[])
onMounted(async()=>{ try{ d.value=(await api.get('/dashboard/summary')).data }catch(e){ error.value=errMsg(e) } finally{ loading.value=false } })
</script>
