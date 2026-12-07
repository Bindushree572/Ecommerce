import { useEffect, useRef, useState } from 'react'
import { useNavigate, Link, NavLink } from 'react-router-dom'
import toast from 'react-hot-toast'
import { useAuth } from '../context/AuthContext'
import NotificationBell from './NotificationBell'
import './Navbar.css'

export default function Navbar() {
  const { user, logout } = useAuth()
  const navigate = useNavigate()
  const [menuOpen, setMenuOpen] = useState(false)       // profile card
  const [sidebarOpen, setSidebarOpen] = useState(false) // page-links sidebar
  const menuRef = useRef(null)

  const isAdmin = user?.role === 'Admin'
  const homePath = isAdmin ? '/admin-home' : '/user-home'

  const fullName = user?.fullName || 'Account'
  const initial = fullName.trim()[0]?.toUpperCase() || '?'

  // close the profile card when clicking anywhere else, or pressing Escape
  useEffect(() => {
    if (!menuOpen) return
    function onClick(e) {
      if (menuRef.current && !menuRef.current.contains(e.target)) setMenuOpen(false)
    }
    function onKey(e) {
      if (e.key === 'Escape') setMenuOpen(false)
    }
    document.addEventListener('mousedown', onClick)
    document.addEventListener('keydown', onKey)
    return () => {
      document.removeEventListener('mousedown', onClick)
      document.removeEventListener('keydown', onKey)
    }
  }, [menuOpen])

  // sidebar: close on Escape, and stop the page behind it from scrolling while it is open
  useEffect(() => {
    if (!sidebarOpen) return
    function onKey(e) {
      if (e.key === 'Escape') setSidebarOpen(false)
    }
    document.addEventListener('keydown', onKey)
    const previousOverflow = document.body.style.overflow
    document.body.style.overflow = 'hidden'
    return () => {
      document.removeEventListener('keydown', onKey)
      document.body.style.overflow = previousOverflow
    }
  }, [sidebarOpen])

  function handleLogout() {
    setMenuOpen(false)
    
    setSidebarOpen(false)
    toast.success('Logged out successfully')
    logout()
    navigate('/login')
  }

  // the links shown in the sidebar
  const links = isAdmin
    ? [{ to: '/admin-home', label: 'Dashboard' }]
    : [
        { to: '/products', label: 'Products'  },
        { to: '/wishlist', label: 'Wishlist'  },
        { to: '/cart', label: 'Cart' },
        { to: '/orders', label: 'Orders' },
      ]

  return (
    <nav className="navbar">
      <div className="navbar-left">
        <button
          type="button"
          className="menu-toggle"
          onClick={() => setSidebarOpen((o) => !o)}
          aria-label={sidebarOpen ? 'Close menu' : 'Open menu'}
          aria-expanded={sidebarOpen}
          aria-controls="app-sidebar"
        >
          <svg viewBox="0 0 24 24" width="22" height="22" aria-hidden="true">
            <path d="M4 6h16M4 12h16M4 18h16" stroke="currentColor" strokeWidth="2" strokeLinecap="round" />
          </svg>
        </button>

        <Link to={homePath} className="brand" style={{ color: 'white', textDecoration: 'none' }}>
          Ecommerce App
        </Link>
      </div>

      <div className="navbar-right">
        {/* the bell stays in the top bar, customers only */}
        {!isAdmin && <NotificationBell />}

        {/* profile: only the avatar shows; click it to see the name and Logout */}
        <div className="profile" ref={menuRef}>
          <button
            type="button"
            className="profile-avatar-btn"
            onClick={() => setMenuOpen((o) => !o)}
            aria-haspopup="menu"
            aria-expanded={menuOpen}
            aria-label="Open profile menu"
            title={fullName}
          >
            {initial}
          </button>

          {menuOpen && (
            <div className="profile-menu" role="menu">
              <div className="profile-menu-head">
                <span className="profile-avatar-lg" aria-hidden="true">{initial}</span>
                <div className="profile-menu-text">
                  <strong>{fullName}</strong>
                  {user?.email && <span>{user.email}</span>}
                </div>
              </div>

              <button type="button" className="profile-logout" role="menuitem" onClick={handleLogout}>
                <span aria-hidden="true">⎋</span> Logout
              </button>
            </div>
          )}
        </div>
      </div>

      {/* dark layer behind the sidebar: click it to close */}
      <div
        className={`sidebar-overlay ${sidebarOpen ? 'open' : ''}`}
        onClick={() => setSidebarOpen(false)}
        aria-hidden="true"
      />

      {/* the sidebar */}
      <aside id="app-sidebar" className={`sidebar ${sidebarOpen ? 'open' : ''}`} aria-label="Main menu">
        <div className="sidebar-head">
          <span className="sidebar-title">Menu</span>
          <button
            type="button"
            className="sidebar-close"
            onClick={() => setSidebarOpen(false)}
            aria-label="Close menu"
          >
            ✕
          </button>
        </div>

        <div className="sidebar-links">
          {links.map((l) => (
            <NavLink
              key={l.to}
              to={l.to}
              className={({ isActive }) => `sidebar-link ${isActive ? 'active' : ''}`}
              onClick={() => setSidebarOpen(false)}
            >
              <span className="sidebar-icon" aria-hidden="true">{l.icon}</span>
              {l.label}
            </NavLink>
          ))}
        </div>
      </aside>
    </nav>
  )
}