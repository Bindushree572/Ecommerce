import { createContext, useContext, useState } from 'react'
import api from '../api/axiosInstance'

// Context = a way to share data (like "who is logged in") with any
// component in the tree, without manually passing it down through props.
const AuthContext = createContext(null)

export function AuthProvider({ children }) {
  // On first load, check localStorage in case the user refreshed the page -
  // this keeps them logged in across refreshes.
  const [user, setUser] = useState(() => {
    const saved = localStorage.getItem('user')
    return saved ? JSON.parse(saved) : null
  })

  // Called after a successful login / register / Google login.
  function login(authResponse) {
    const userData = {
      fullName: authResponse.fullName,
      role: authResponse.role,
    }
    localStorage.setItem('token', authResponse.token)
    localStorage.setItem('refreshToken', authResponse.refreshToken)
    localStorage.setItem('user', JSON.stringify(userData))
    setUser(userData)
  }

  function logout() {
    const refreshToken = localStorage.getItem('refreshToken')

    // Clear the browser first, so the customer is logged out instantly
    // even if the server call fails.
    localStorage.removeItem('token')
    localStorage.removeItem('refreshToken')
    localStorage.removeItem('user')
    setUser(null)

    // Tell the server to stop accepting this refresh token.
    if (refreshToken) {
      api.post('/auth/logout', { refreshToken }).catch(() => {})
    }
  }

  return (
    <AuthContext.Provider value={{ user, login, logout }}>
      {children}
    </AuthContext.Provider>
  )
}

// Custom hook - lets any component do: const { user, login, logout } = useAuth()
export function useAuth() {
  return useContext(AuthContext)
}