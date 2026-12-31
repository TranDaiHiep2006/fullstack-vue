import { createRouter, createWebHistory } from 'vue-router'

const routes = [
  { path: '/login', component: () => import('../views/LoginView.vue'), meta: { guest: true } },
  { path: '/', redirect: '/catalog' },
  { path: '/catalog', component: () => import('../views/CatalogView.vue') },
  { path: '/books/:id', component: () => import('../views/BookDetailView.vue'), props: true },
  { path: '/profile', component: () => import('../views/ProfileView.vue') },
  { path: '/my-loans', component: () => import('../views/MyLoansView.vue') },
  { path: '/my-fines', component: () => import('../views/MyFinesView.vue') },
  { path: '/my-reservations', component: () => import('../views/MyReservationsView.vue') },
  { path: '/notifications', component: () => import('../views/NotificationsView.vue') },
  { path: '/dashboard', component: () => import('../views/DashboardView.vue'), meta: { staff: true } },
  { path: '/manage', component: () => import('../views/ManageView.vue'), meta: { staff: true } },
  { path: '/staff/loans/pending', component: () => import('../views/StaffLoansView.vue'), props: { mode: 'pending' }, meta: { staff: true } },
  { path: '/staff/loans', component: () => import('../views/StaffLoansView.vue'), props: { mode: 'all' }, meta: { staff: true } },
  { path: '/staff/returns', component: () => import('../views/StaffReturnsView.vue'), meta: { staff: true } },
  { path: '/staff/fines', component: () => import('../views/StaffFinesView.vue'), meta: { staff: true } },
  { path: '/staff/reservations', component: () => import('../views/StaffReservationsView.vue'), meta: { staff: true } },
  { path: '/staff/readers', component: () => import('../views/ReadersView.vue'), meta: { staff: true } },
  { path: '/staff/import', component: () => import('../views/ImportBooksView.vue'), meta: { staff: true } },
  { path: '/staff/reports', component: () => import('../views/ReportsView.vue'), meta: { staff: true } },
  { path: '/staff/audit-logs', component: () => import('../views/AuditLogsView.vue'), meta: { staff: true } },
  { path: '/staff/settings', component: () => import('../views/SettingsView.vue'), meta: { staff: true } },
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
