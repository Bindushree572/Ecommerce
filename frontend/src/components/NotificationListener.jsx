import { useEffect, useRef } from 'react'
import { useNavigate } from 'react-router-dom'
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr'
import toast from 'react-hot-toast'
import { useAuth } from '../context/AuthContext'
import { useNotifications } from '../context/NotificationContext'
import { HUB_URL, getFreshToken } from '../api/axiosInstance'

// Renders nothing. While a customer is logged in it keeps ONE SignalR connection open
// (it is not rebuilt when you change pages), shows a toast and adds an entry to the
// navbar bell whenever "ProductBackInStock" arrives.
export default function NotificationListener() {
  const { user } = useAuth()
  const { addNotification, setConnected } = useNotifications()
  const navigate = useNavigate()

  // `navigate` changes on every page change. Keep it in a ref so the connection
  // effect below does NOT depend on it (otherwise it reconnects on every navigation).
  const navigateRef = useRef(navigate)
  useEffect(() => { navigateRef.current = navigate }, [navigate])

  const isCustomer = user?.role === 'User'

  useEffect(() => {
    // Only customers have wishlists; admins don't need the connection.
    if (!isCustomer) return

    let cancelled = false

    const connection = new HubConnectionBuilder()
      .withUrl(HUB_URL, {
        // Browsers can't put headers on a WebSocket, so SignalR sends this as ?access_token=...
        // getFreshToken() refreshes the JWT first if it has expired or is about to.
        accessTokenFactory: () => getFreshToken(),
      })
      // Keep retrying forever (2s, then 5s, then every 10s) instead of giving up after ~40s
      .withAutomaticReconnect({
        nextRetryDelayInMilliseconds: (ctx) =>
          ctx.previousRetryCount === 0 ? 2000 : ctx.previousRetryCount < 5 ? 5000 : 10000,
      })
      .configureLogging(LogLevel.Critical)   // real failures are reported by the catch below
      .build()

    connection.on('ProductBackInStock', (payload) => {
      console.log('📩 Got ProductBackInStock', payload)

      addNotification(payload)   // goes into the navbar bell list

      toast(
        (t) => (
          <span>
            {payload.message}{' '}
            <button
              className="toast-view-btn"
              onClick={() => {
                toast.dismiss(t.id)
                navigateRef.current(`/products/${payload.productId}`)
              }}
            >
              View
            </button>
          </span>
        ),
        { icon: '🎉', duration: 8000 }
      )
      // Let any open page (wishlist, product detail) refresh its stock figures.
      window.dispatchEvent(new CustomEvent('stock-updated', { detail: payload }))
    })

    // Keep the bell's green/red dot in sync with the real connection state
    connection.onreconnecting(() => setConnected(false))
    connection.onreconnected(() => { console.log('✅ SignalR reconnected'); setConnected(true) })
    connection.onclose(() => setConnected(false))

    connection.start()
      .then(() => {
        if (cancelled) return
        console.log('✅ SignalR connected')
        setConnected(true)
      })
      .catch((err) => {
        // React StrictMode mounts/unmounts once in dev, which aborts the first negotiation - not a real error.
        if (!cancelled) console.error('❌ SignalR connection failed:', err)
      })

    return () => {
      cancelled = true
      setConnected(false)
      connection.off('ProductBackInStock')
      connection.stop()
    }
  }, [isCustomer, addNotification, setConnected])

  return null
}