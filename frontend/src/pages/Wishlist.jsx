import { useCallback, useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import toast from 'react-hot-toast'
import axiosInstance from '../api/axiosInstance'
import Navbar from '../components/Navbar'

export default function Wishlist() {
  const [items, setItems] = useState([])
  const [loading, setLoading] = useState(true)

  const load = useCallback(async () => {
    try {
      const res = await axiosInstance.get('/wishlist')
      setItems(res.data)
    } catch {
      toast.error('Could not load your wishlist')
    } finally {
      setLoading(false)
    }
  }, [])

  useEffect(() => { load() }, [load])

  // When SignalR announces a restock, reload so the stock labels update live.
  useEffect(() => {
    window.addEventListener('stock-updated', load)
    return () => window.removeEventListener('stock-updated', load)
  }, [load])

  async function handleRemove(productId) {
    try {
      await axiosInstance.delete(`/wishlist/${productId}`)
      setItems((prev) => prev.filter((i) => i.productId !== productId))
      toast.success('Removed from wishlist')
    } catch (err) {
      toast.error(err.response?.data?.message || 'Failed to remove')
    }
  }

  return (
    <div>
      <Navbar />
      <div className="home-page user-theme">
        <h1>My Wishlist</h1>

        {loading ? (
          <p>Loading...</p>
        ) : items.length === 0 ? (
          <p>
            Your wishlist is empty. <Link to="/products">Browse products</Link> and tap
            "Add to Wishlist" - you'll be notified here when something is back in stock.
          </p>
        ) : (
          <div className="product-grid">
            {items.map((item) => (
              <div className="product-card" key={item.productId}>
                <Link to={`/products/${item.productId}`} className="card-link">
                  <div className="product-image-wrap">
                    {item.imageUrl ? (
                      <img src={item.imageUrl} alt={item.name} className="product-image" />
                    ) : (
                      <div className="product-image-placeholder">No image</div>
                    )}
                  </div>
                  <h3>{item.name}</h3>
                  <p className="product-price">₹{item.price.toLocaleString()}</p>
                  <p className="product-stock">
                    {item.quantity > 0 ? `In stock: ${item.quantity}` : 'Out of stock'}
                  </p>
                </Link>
                <button className="wishlist-remove-btn" onClick={() => handleRemove(item.productId)}>
                  Remove
                </button>
              </div>
            ))}
          </div>
        )}
      </div>
    </div>
  )
}