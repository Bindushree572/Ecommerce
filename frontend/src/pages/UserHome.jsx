import { useNavigate } from 'react-router-dom'
import { useAuth } from '../context/AuthContext'
import Navbar from '../components/Navbar'

export default function UserHome() {
  const { user } = useAuth()
  const navigate = useNavigate()

  // "Ramya Kumar" -> "Ramya"
  const firstName = (user?.fullName || '').trim().split(/\s+/)[0] || 'there'

  return (
    <div>
      <Navbar />
      <div className="home-page user-theme">
        <section className="uh-hero">
          <span className="uh-eyebrow">Welcome back</span>

          <h1 className="uh-title">
            Hello, <span className="uh-name">{firstName}</span>!
          </h1>

          <p className="uh-sub">
            Explore our collection of products, discover great deals, and enjoy a smooth shopping experience.
          </p>

          <div className="uh-actions">
            <button type="button" className="uh-btn uh-btn-primary" onClick={() => navigate('/products')}>
              Explore Products
              <span className="uh-arrow" aria-hidden="true">→</span>
            </button>
            <button type="button" className="uh-btn uh-btn-secondary" onClick={() => navigate('/orders')}>
              My Orders
            </button>
          </div>
        </section>
      </div>
    </div>
  )
}