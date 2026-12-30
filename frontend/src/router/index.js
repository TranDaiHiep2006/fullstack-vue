import { createRouter, createWebHistory } from 'vue-router'
import LoginView from '../views/LoginView.vue'
import CatalogView from '../views/CatalogView.vue'
import BookDetailView from '../views/BookDetailView.vue'
import ProfileView from '../views/ProfileView.vue'
import DashboardView from '../views/DashboardView.vue'
import ManageView from '../views/ManageView.vue'
const routes=[
 {path:'/login',component:LoginView,meta:{guest:true}},
 {path:'/',redirect:'/catalog'},
 {path:'/catalog',component:CatalogView},
 {path:'/books/:id',component:BookDetailView,props:true},
 {path:'/profile',component:ProfileView},
 {path:'/dashboard',component:DashboardView,meta:{staff:true}},
 {path:'/manage',component:ManageView,meta:{staff:true}},
]
const router=createRouter({history:createWebHistory(),routes})
router.beforeEach(to=>{
 const raw=localStorage.getItem('user'); const user=raw?JSON.parse(raw):null
 if(to.meta.guest){ if(user) return '/catalog'; return true }
 if(!localStorage.getItem('token')||!user) return '/login'
 if(to.meta.staff && !['Librarian','Admin'].includes(user.Role)) return '/catalog'
 return true
})
export default router
