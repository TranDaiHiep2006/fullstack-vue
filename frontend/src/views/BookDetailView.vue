<template><div>
<v-btn variant="text" prepend-icon="mdi-arrow-left" @click="$router.back()">Quay lại</v-btn>
<v-alert v-if="error" type="error" variant="tonal" class="my-4">{{error}}</v-alert>
<v-skeleton-loader v-if="loading" type="card"/>
<template v-else-if="book"><v-card elevation="0" class="pa-6"><v-row>
<v-col cols="12" md="3" class="d-flex justify-center"><BookCover :book="book" :size="150"/></v-col>
<v-col cols="12" md="9"><h1 class="page-title">{{book.Title}}</h1><div class="meta mb-3">{{book.Author}}</div>
<v-row dense><v-col cols="6" md="3" v-for="f in fields" :key="f.k"><div class="meta">{{f.k}}</div><div class="font-weight-medium">{{f.v}}</div></v-col></v-row>
<v-chip :color="book.AvailableCopies>0?'success':'error'" variant="tonal" class="mt-3">{{book.AvailableCopies>0?('Còn '+book.AvailableCopies+' bản'): 'Hết sách — chờ trả/đặt trước ở phase sau'}}</v-chip>
<p class="mt-4" style="line-height:1.7">{{book.Description||'Chưa có mô tả.'}}</p>
<v-alert type="info" variant="tonal" class="mt-4">Đăng ký mượn sách sẽ có ở Phase P2. Phase P1 chỉ hiển thị danh mục và tình trạng sách thật từ cơ sở dữ liệu.</v-alert>
</v-col></v-row></v-card>
<v-card elevation="0" class="mt-4 pa-4"><div class="section-title mb-3">Bản sao vật lý ({{book.Copies.length}})</div>
<v-table density="compact"><thead><tr><th>Mã bản sao</th><th>Vị trí kệ</th><th>Tình trạng vật lý</th><th>Trạng thái</th></tr></thead><tbody><tr v-for="c in book.Copies" :key="c.Id"><td class="mono">{{c.CopyCode}}</td><td>{{c.ShelfLocation||'—'}}</td><td>{{c.Condition}}</td><td><StatusChip :status="c.Status"/></td></tr></tbody></v-table></v-card></template>
</div></template>
<script setup>
import {ref,computed,onMounted} from 'vue'; import {api,errMsg} from '../api/http'; import BookCover from '../components/BookCover.vue'; import StatusChip from '../components/StatusChip.vue'
const props=defineProps({id:[String,Number]}),book=ref(null),loading=ref(true),error=ref('')
const fields=computed(()=> book.value?[{k:'ISBN',v:book.value.Isbn},{k:'Danh mục',v:book.value.CategoryName},{k:'Nhà xuất bản',v:book.value.Publisher||'—'},{k:'Năm xuất bản',v:book.value.PublicationYear||'—'},{k:'Ngôn ngữ',v:book.value.Language},{k:'Số trang',v:book.value.PageCount||'—'},{k:'Vị trí kệ',v:book.value.ShelfLocation||'—'},{k:'Tổng bản sao',v:book.value.TotalCopies}]:[])
onMounted(async()=>{ try{ book.value=(await api.get('/books/'+props.id)).data }catch(e){ error.value=errMsg(e) } finally{ loading.value=false } })
</script>
