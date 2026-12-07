import { createContext, useCallback, useContext, useEffect, useState } from 'react'
import { useAuth } from './AuthContext'

// Holds the list of received notifications + the live-connection status,
// so the navbar bell and the SignalR listener can share them.
const NotificationContext = createContext(null)

const STORAGE_KEY = 'notifications'
const MAX_KEPT = 30

function readSaved() {
  try { return JSON.parse(localStorage.getItem(STORAGE_KEY) || '[]') } catch { return [] }
}

function save(list) {
  try { localStorage.setItem(STORAGE_KEY, JSON.stringify(list)) } catch { /* storage unavailable - ignore */ }
}

export function NotificationProvider({ children }) {
  const { user } = useAuth()
  const [notifications, setNotifications] = useState([])
  const [connected, setConnected] = useState(false)

  // Logged in -> load the saved list. Logged out -> wipe it.
  useEffect(() => {
    if (user) {
      setNotifications(readSaved())
    } else {
      setNotifications([])
      try { localStorage.removeItem(STORAGE_KEY) } catch { /* ignore */ }
    }
  }, [user])

  const addNotification = useCallback((payload) => {
    const item = {
      id: `${Date.now()}-${Math.random()}`,
      productId: payload.productId,
      message: payload.message,
      time: new Date().toISOString(),
      read: false,
    }
    setNotifications((prev) => {
      const next = [item, ...prev].slice(0, MAX_KEPT)
      save(next)
      return next
    })
  }, [])

  const markAllRead = useCallback(() => {
    setNotifications((prev) => {
      if (!prev.some((n) => !n.read)) return prev
      const next = prev.map((n) => ({ ...n, read: true }))
      save(next)
      return next
    })
  }, [])

  const clearAll = useCallback(() => {
    setNotifications([])
    save([])
  }, [])

  const unreadCount = notifications.filter((n) => !n.read).length

  return (
    <NotificationContext.Provider
      value={{ notifications, unreadCount, connected, setConnected, addNotification, markAllRead, clearAll }}
    >
      {children}
    </NotificationContext.Provider>
  )
}

export function useNotifications() {
  return useContext(NotificationContext)
}