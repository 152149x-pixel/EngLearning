import axios, { type AxiosRequestConfig, type AxiosResponse } from 'axios'

const http = axios.create({
  baseURL: import.meta.env.VITE_API_BASE_URL || 'http://localhost:5071',
  headers: {
    'Content-Type': 'application/json',
  },
})

http.interceptors.request.use((config) => {
  const token = localStorage.getItem('token')
  if (token) {
    config.headers.Authorization = `Bearer ${token}`
  }
  return config
})

http.interceptors.response.use(
  (response) => response.data,
  (error) => {
    if (error.response?.status === 401) {
      localStorage.removeItem('token')
      window.location.href = '/login'
    }

    const message = error.response?.data?.message || '服务器错误，请稍后再试。'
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
