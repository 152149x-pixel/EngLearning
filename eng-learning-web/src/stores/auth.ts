import { defineStore } from 'pinia'
import api from '../api/client'
import type { AuthResponse, UserProfile } from '../types/api'

function clearAuthStorage() {
  localStorage.removeItem('user')
  localStorage.removeItem('sessionExpiresAt')
  localStorage.removeItem('accessTokenExpiresAt')
  localStorage.removeItem('token')
}

function savePublicSession(data: AuthResponse) {
  localStorage.setItem('user', JSON.stringify(data.user))
  localStorage.setItem('sessionExpiresAt', data.accessTokenExpiresAt)
  localStorage.removeItem('accessTokenExpiresAt')
  localStorage.removeItem('token')
}

export const useAuthStore = defineStore('auth', {
  state: () => ({
    user: JSON.parse(localStorage.getItem('user') || 'null') as UserProfile | null,
    sessionExpiresAt: localStorage.getItem('sessionExpiresAt') || '',
  }),
  getters: {
    isAuthenticated: (state) => !!state.user && !!state.sessionExpiresAt,
  },
  actions: {
    async login(credentials: { username: string; password: string }) {
      const data = await api.post<AuthResponse>('/api/auth/login', credentials)
      this.user = data.user
      this.sessionExpiresAt = data.accessTokenExpiresAt
      savePublicSession(data)
      return data
    },
    async register(userData: { username: string; password: string; displayName?: string }) {
      const data = await api.post<AuthResponse>('/api/auth/register', userData)
      this.user = data.user
      this.sessionExpiresAt = data.accessTokenExpiresAt
      savePublicSession(data)
      return data
    },
    async logout() {
      try {
        await api.post('/api/auth/logout')
      } catch {
        // Ignore logout request failures; local session still needs to be cleared.
      }
      this.user = null
      this.sessionExpiresAt = ''
      clearAuthStorage()
    },
    async checkSession() {
      try {
        const data = await api.get<UserProfile>('/api/auth/me')
        this.user = data
        localStorage.setItem('user', JSON.stringify(data))
        return true
      } catch {
        this.user = null
        this.sessionExpiresAt = ''
        clearAuthStorage()
        return false
      }
    },
  },
})
