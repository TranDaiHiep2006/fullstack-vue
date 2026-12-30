import { createRouter, createWebHistory } from 'vue-router'
import LoginView from '../views/LoginView.vue'
import CatalogView from '../views/CatalogView.vue'
import BookDetailView from '../views/BookDetailView.vue'
import ProfileView from '../views/ProfileView.vue'
import DashboardView from '../views/DashboardView.vue'
import ManageView from '../views/ManageView.vue'
import MyLoansView from '../views/MyLoansView.vue'
import MyFinesView from '../views/MyFinesView.vue'
import NotificationsView from '../views/NotificationsView.vue'
import StaffLoansView from '../views/StaffLoansView.vue'
import StaffReturnsView from '../views/StaffReturnsView.vue'
import StaffFinesView from '../views/StaffFinesView.vue'

const routes = [
  { path: '/login', component: LoginView, meta: { guest: true } },
  { path: '/', redirect: '/catalog' },
  { path: '/catalog', component: CatalogView },
  { path: '/books/:id', component: BookDetailView, props: true },
  { path: '/profile', component: ProfileView },
  { path: '/my-loans', component: MyLoansView },
  { path: '/my-fines', component: MyFinesView },
  { path: '/notifications', component: NotificationsView },
  { path: '/dashboard', component: DashboardView, meta: { staff: true } },
  { path: '/manage', component: ManageView, meta: { staff: true } },
  { path: '/staff/loans/pending', component: StaffLoansView, props: { mode: 'pending' }, meta: { staff: true } },
  { path: '/staff/loans', component: StaffLoansView, props: { mode: 'all' }, meta: { staff: true } },
  { path: '/staff/returns', component: StaffReturnsView, meta: { staff: true } },
  { path: '/staff/fines', component: StaffFinesView, meta: { staff: true } },
]

const router = createRouter({ history: createWebHistory(), routes })

router.beforeEach((to) => {
  const raw = localStorage.getItem('user')
  const user = raw ? JSON.parse(raw) : null
  if (to.meta.guest) {
    if (user) return '/catalog'
    return true
  }
  if (!localStorage.getItem('token') || !user) return '/login'
  if (to.meta.staff && !['Librarian', 'Admin'].includes(user.Role)) return '/catalog'
  return true
})

export default router
