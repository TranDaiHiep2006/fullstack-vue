<template>
<router-view v-if="$route.path==='/login'"/>
<template v-else>
<v-app><v-navigation-drawer permanent width="224" color="#ffffff" style="border-right:1px solid #e2e8f0">
<div class="pa-4 d-flex align-center ga-3"><v-avatar color="primary" rounded="lg"><v-icon color="white">mdi-book-open-variant</v-icon></v-avatar><div><div class="font-weight-bold" style="font-size:14px;line-height:1.3">Thư viện<br>Đại học Đại Nam</div></div></div>
<v-divider/>
<v-list density="compact" nav>
<v-list-item title="Danh mục sách" prepend-icon="mdi-magnify" to="/catalog" exact/>
<v-list-item title="Thẻ bạn đọc" prepend-icon="mdi-card-account-details" to="/profile"/>
<v-list-item v-if="auth.isStaff" title="Bảng điều khiển" prepend-icon="mdi-view-dashboard" to="/dashboard"/>
<v-list-item v-if="auth.isStaff" title="Quản lý sách" prepend-icon="mdi-bookshelf" to="/manage"/>
</v-list>
<template #append><div class="pa-3"><v-card variant="outlined" class="pa-3"><div class="d-flex align-center ga-2"><v-avatar size="36" color="primary"><span class="text-white text-caption">{{initials}}</span></v-avatar><div style="min-width:0"><div class="text-body-2 font-weight-semibold text-truncate">{{auth.user?.FullName}}</div><div class="meta text-truncate">{{roleLabel}} • <span class="mono">{{auth.user?.Username}}</span></div></div></div><v-btn block variant="text" prepend-icon="mdi-logout" class="mt-2 justify-start" @click="logout">Đăng xuất</v-btn></v-card></div></template>
</v-navigation-drawer>
<v-main><v-app-bar elevation="0" height="56" style="border-bottom:1px solid #e2e8f0;background:#fff">
<v-app-bar-title class="text-body-1 font-weight-semibold">{{title}}</v-app-bar-title>
<template #append><span class="meta mr-3 d-none d-sm-block">{{today}}</span><v-btn icon="mdi-account-circle" @click="$router.push('/profile')"/></template>
</v-app-bar><v-container fluid class="pa-6" style="max-width:1280px;margin:0 auto"><router-view/></v-container></v-main>
</v-app></template>
</template>
<script setup>
import {computed} from 'vue'; import {useRoute,useRouter} from 'vue-router'; import {useAuth} from './stores/auth'
const route=useRoute(),router=useRouter(),auth=useAuth()
const title=computed(()=>({ '/catalog':'Tìm kiếm sách','/profile':'Thẻ bạn đọc','/dashboard':'Bảng điều khiển','/manage':'Quản lý sách'}[route.path]|| (route.path.startsWith('/books/')?'Chi tiết sách':'')))
const today=new Date().toLocaleDateString('vi-VN',{weekday:'long',day:'2-digit',month:'2-digit',year:'numeric'})
const initials=computed(()=> auth.user? auth.user.FullName.trim().split(/\s+/).slice(-2).map(x=>x[0]).join('').toUpperCase():'')
const roleLabel=computed(()=>({Student:'Sinh viên',Librarian:'Thủ thư',Admin:'Quản trị'}[auth.user?.Role]||''))
function logout(){ auth.logout(); router.push('/login') }
</script>
