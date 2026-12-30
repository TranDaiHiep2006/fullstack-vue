import { defineStore } from 'pinia'
import { ref, computed } from 'vue'
import { api } from '../api/http'

export const useAuth = defineStore('auth', () => {
  const user = ref(JSON.parse(localStorage.getItem('user') || 'null'))
  const isStaff = computed(() => user.value?.Role === 'Librarian' || user.value?.Role === 'Admin')
  const isAdmin = computed(() => user.value?.Role === 'Admin')

  async function login(username, password) {
    const { data } = await api.post('/auth/login', { Username: username, Password: password })
    localStorage.setItem('token', data.Token)
    user.value = data.User
    localStorage.setItem('user', JSON.stringify(data.User))
    return data.User
  }

  async function refresh() {
    const { data } = await api.get('/auth/me')
    user.value = data
    localStorage.setItem('user', JSON.stringify(data))
    return data
  }

  function logout() {
    localStorage.removeItem('token')
    localStorage.removeItem('user')
    user.value = null
  }

  return { user, isStaff, isAdmin, login, refresh, logout }
})
