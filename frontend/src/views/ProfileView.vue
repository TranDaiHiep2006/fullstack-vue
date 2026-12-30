<template><div><h1 class="page-title mb-4">Thẻ bạn đọc</h1>
<v-alert v-if="error" type="error" variant="tonal" class="mb-4">{{error}}</v-alert>
<v-skeleton-loader v-if="loading" type="card"/>
<v-card v-else-if="u" elevation="0" class="pa-6"><v-row>
<v-col cols="12" md="4"><v-avatar size="88" color="primary"><span class="text-h5 text-white">{{initials}}</span></v-avatar><div class="section-title mt-3">{{u.FullName}}</div><div class="meta mono">{{u.Username}}</div><v-chip color="success" variant="tonal" class="mt-2">{{u.IsActive?'Thẻ đang hoạt động':'Thẻ đã khóa'}}</v-chip></v-col>
<v-col md="8"><v-row dense>
<v-col cols="6" md="4" v-for="f in fields" :key="f.k"><div class="meta">{{f.k}}</div><div class="font-weight-medium">{{f.v}}</div></v-col>
</v-row>
<v-divider class="my-5"/><div class="section-title mb-2">Tóm tắt mượn/trả (dữ liệu thật)</div>
<v-row><v-col cols="6" md="3"><v-card variant="outlined" class="pa-4 text-center"><div class="text-h5">{{u.ActiveLoanCount}}</div><div class="meta">Sách đang mượn</div></v-card></v-col>
<v-col cols="6" md="3"><v-card variant="outlined" class="pa-4 text-center"><div class="text-h5">{{u.UnpaidFineCount}}</div><div class="meta">Khoản phạt chưa đóng</div></v-card></v-col>
<v-col cols="6" md="3"><v-card variant="outlined" class="pa-4 text-center"><div class="text-h5">{{fmtMoney(u.UnpaidFineTotal)}}</div><div class="meta">Tổng phạt chưa đóng</div></v-card></v-col></v-row>
<v-alert type="warning" variant="tonal" class="mt-4" v-if="u.UnpaidFineTotal>0">Bạn có phạt chưa đóng — theo quy định P2 bạn sẽ bị chặn đăng ký mượn mới đến khi đóng phạt.</v-alert>
</v-col></v-row></v-card></div></template>
<script setup>
import {ref,computed,onMounted} from 'vue'; import {useAuth} from '../stores/auth'; import {errMsg,fmtDate,fmtMoney} from '../api/http'
const auth=useAuth(),u=ref(null),loading=ref(true),error=ref('')
const initials=computed(()=> u.value? u.value.FullName.trim().split(/\s+/).slice(-2).map(x=>x[0]).join('').toUpperCase():'')
const fields=computed(()=> u.value?[{k:'Mã sinh viên',v:u.value.Username},{k:'Lớp',v:u.value.ClassCode||'—'},{k:'Khoa',v:u.value.Faculty||'—'},{k:'Email',v:u.value.Email},{k:'Điện thoại',v:u.value.Phone||'—'},{k:'Vai trò',v:u.value.Role},{k:'Ngày cấp thẻ',v:fmtDate(u.value.CardIssuedAt)},{k:'Ngày hết hạn thẻ',v:fmtDate(u.value.CardExpiresAt)}]:[])
onMounted(async()=>{ try{ u.value=await auth.refresh() }catch(e){ error.value=errMsg(e) } finally{ loading.value=false } })
</script>
