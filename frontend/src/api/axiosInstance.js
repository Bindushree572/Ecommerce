import axios from 'axios'

// Change this if your backend runs on a different port.
// Check the terminal output when you run "dotnet run" - it prints the actual URL.
const BASE_URL = 'http://localhost:5100/api'

// SignalR hub (real-time notifications). Same host/port as the API, but NOT under /api.
export const HUB_URL = 'http://localhost:5100/hubs/notifications'

const axiosInstance = axios.create({
  baseURL: BASE_URL,
})

// Request interceptors - Attach the saved token to every request.
axiosInstance.interceptors.request.use((config) => {
  const token = localStorage.getItem('token')
  if (token) {
    config.headers.Authorization = `Bearer ${token}`
  }
  return config
})

//  Automatic token refresh 

// While a refresh is running, every other failed request waits for this
// same promise, so only ONE refresh call is made.
let refreshPromise = null

function clearLoginAndGoToLogin() {
  localStorage.removeItem('token')
  localStorage.removeItem('refreshToken')
  localStorage.removeItem('user')
  if (window.location.pathname !== '/login') {
    window.location.href = '/login'
  }
}

async function refreshTokens() {
  const refreshToken = localStorage.getItem('refreshToken')
  // Plain axios (not axiosInstance), so this call can't trigger the
  // interceptor below and loop forever.
  const res = await axios.post(`${BASE_URL}/auth/refresh`, { refreshToken })
  localStorage.setItem('token', res.data.token)
  localStorage.setItem('refreshToken', res.data.refreshToken)
  return res.data.token
}

axiosInstance.interceptors.response.use(
  (response) => response,
  async (error) => {
    const original = error.config
    const status = error.response?.status

    if (status !== 401 || !original) {
      return Promise.reject(error)
    }

    // 401 from login/register/refresh/logout is not "token expired".
    if (original.url && original.url.includes('/auth/')) {
      return Promise.reject(error)
    }

    // Guest with no token: nothing to refresh.
    if (!localStorage.getItem('token')) {
      return Promise.reject(error)
    }

    // Already retried once and still 401: give up.
    if (original._retry) {
      clearLoginAndGoToLogin()
      return Promise.reject(error)
    }

    // Logged in before refresh tokens existed: no way to refresh.
    if (!localStorage.getItem('refreshToken')) {
      clearLoginAndGoToLogin()
      return Promise.reject(error)
    }

    original._retry = true

    try {
      if (!refreshPromise) {
        refreshPromise = refreshTokens().finally(() => {
          refreshPromise = null
        })
      }
      const newToken = await refreshPromise
      original.headers.Authorization = `Bearer ${newToken}`
      return axiosInstance(original)
    } catch (refreshError) {
      clearLoginAndGoToLogin()
      return Promise.reject(refreshError)
    }
  }
)

// Returns a valid JWT for SignalR. If the saved one is expired (or about to be),
// it refreshes first, sharing the same refresh call as the axios interceptor.
export async function getFreshToken() {
  const token = localStorage.getItem('token')
  if (!token) return ''

  let expiresSoon = false
  try {
    const payload = JSON.parse(atob(token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/')))
    expiresSoon = payload.exp * 1000 < Date.now() + 30000
  } catch {
    expiresSoon = true
  }

  if (!expiresSoon || !localStorage.getItem('refreshToken')) return token

  try {
    if (!refreshPromise) {
      refreshPromise = refreshTokens().finally(() => {
        refreshPromise = null
      })
    }
    return await refreshPromise
  } catch {
    return token
  }
}

export default axiosInstance