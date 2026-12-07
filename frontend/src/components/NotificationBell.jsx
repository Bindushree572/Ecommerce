import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { useNotifications } from '../context/NotificationContext'

export default function NotificationBell() {
  const { notifications, unreadCount, connected, markAllRead, clearAll } = useNotifications()
  const [open, setOpen] = useState(false)
  const navigate = useNavigate()

  // Closing the dropdown marks everything as read (the red count disappears).
  function close() {
    setOpen(false)
    markAllRead()
  }

  function toggle() {
    if (open) close()
    else setOpen(true)
  }

  function openItem(n) {
    close()
    navigate(`/products/${n.productId}`)
  }

  return (
    <div className="bell-wrap">
      <button
        type="button"
        className="bell-btn"
        onClick={toggle}
        aria-label="Notifications"
        title={connected ? 'Live notifications: connected' : 'Live notifications: disconnected'}
      >
        <svg viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="white" strokeWidth="2"
             strokeLinecap="round" strokeLinejoin="round">
          <path d="M18 8A6 6 0 0 0 6 8c0 7-3 9-3 9h18s-3-2-3-9" />
          <path d="M13.73 21a2 2 0 0 1-3.46 0" />
        </svg>
        <span className={`bell-dot ${connected ? 'on' : 'off'}`} />
        {unreadCount > 0 && <span className="bell-badge">{unreadCount}</span>}
      </button>

      {open && (
        <>
          <div className="bell-backdrop" onClick={close} />
          <div className="bell-menu">
            <div className="bell-menu-header">
              <span>
                Notifications <small className={connected ? 'bell-live on' : 'bell-live off'}>
                  {connected ? '● live' : '● offline'}
                </small>
              </span>
              {notifications.length > 0 && (
                <button type="button" className="bell-clear" onClick={clearAll}>Clear all</button>
              )}
            </div>

            {notifications.length === 0 ? (
              <p className="bell-empty">No notifications yet.</p>
            ) : (
              notifications.map((n) => (
                <div
                  key={n.id}
                  className={`bell-item ${n.read ? '' : 'unread'}`}
                  onClick={() => openItem(n)}
                >
                  <div>{n.message}</div>
                  <small>{new Date(n.time).toLocaleString()}</small>
                </div>
              ))
            )}
          </div>
        </>
      )}
    </div>
  )
}