import axios, { type AxiosRequestConfig, type AxiosResponse } from 'axios'

function getCookie(name: string): string | null {
  const match = document.cookie.match(new RegExp('(^| )' + name + '=([^;]+)'))
  return match ? decodeURIComponent(match[2]) : null
}

const http = axios.create({
  baseURL: import.meta.env.VITE_API_BASE_URL || '',
  headers: {
    'Content-Type': 'application/json',
  },
  withCredentials: true,
})

http.interceptors.request.use((config) => {
  const xsrfToken = getCookie('XSRF-TOKEN')
  if (xsrfToken) {
    config.headers['X-XSRF-TOKEN'] = xsrfToken
  }
  return config
})

let isRefreshing = false
let refreshPromise: Promise<void> | null = null

function clearLocalSession() {
  localStorage.removeItem('user')
  localStorage.removeItem('sessionExpiresAt')
  localStorage.removeItem('accessTokenExpiresAt')
  localStorage.removeItem('token')
}

http.interceptors.response.use(
  (response) => response.data,
  async (error) => {
    const originalRequest = error.config
    const requestUrl = originalRequest?.url || ''

    if (
      error.response?.status === 401 &&
      originalRequest &&
      !originalRequest._retry &&
      !requestUrl.includes('/api/auth/login') &&
      !requestUrl.includes('/api/auth/register') &&
      !requestUrl.includes('/api/auth/refresh')
    ) {
      originalRequest._retry = true

      if (!isRefreshing) {
        isRefreshing = true
        refreshPromise = http
          .post('/api/auth/refresh')
          .then(() => {})
          .catch(() => {
            clearLocalSession()
            window.location.href = '/login'
            throw new Error('Session expired')
          })
          .finally(() => {
            isRefreshing = false
            refreshPromise = null
          })
      }

      await refreshPromise
      return http(originalRequest)
    }

    if (error.response?.status === 401) {
      clearLocalSession()
      window.location.href = '/login'
    }

    const message = error.response?.data?.message || '请求失败，请稍后再试。'
    return Promise.reject(new Error(message))
  },
)

type RequestConfig<D = unknown> = AxiosRequestConfig<D>

const unwrap = <T>(request: Promise<AxiosResponse<T>>): Promise<T> => request as unknown as Promise<T>

const api = {
  get<T = unknown>(url: string, config?: RequestConfig): Promise<T> {
    return unwrap(http.get<T>(url, config))
  },
  post<T = unknown, D = unknown>(url: string, data?: D, config?: RequestConfig<D>): Promise<T> {
    return unwrap(http.post<T>(url, data, config))
  },
  put<T = unknown, D = unknown>(url: string, data?: D, config?: RequestConfig<D>): Promise<T> {
    return unwrap(http.put<T>(url, data, config))
  },
  delete<T = unknown>(url: string, config?: RequestConfig): Promise<T> {
    return unwrap(http.delete<T>(url, config))
  },
}

export default api
