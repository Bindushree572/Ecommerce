import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import axiosInstance from '../api/axiosInstance'
import Navbar from '../components/Navbar'
import toast from 'react-hot-toast'

export default function OrderHistory() {
  const [orders, setOrders] = useState([])
  const [loading, setLoading] = useState(true)

  useEffect(() => {
    loadOrders()
  }, [])

  async function loadOrders() {
    try {
      const res = await axiosInstance.get('/order/my-orders')
      setOrders(res.data)
    } catch (err) {
      console.error('Failed to load orders', err)
      toast.error('Unable to load your orders.')
    } finally {
      setLoading(false)
    }
  }

  function formatPrice(price) {
    return Number(price || 0).toLocaleString('en-IN')
  }

  function getStatusStyle(status) {
    const value = (status || '').toLowerCase()

    if (value.includes('deliver') || value.includes('complete')) {
      return { background: '#dcfce7', color: '#15803d' }
    }

    if (value.includes('cancel')) {
      return { background: '#fee2e2', color: '#dc2626' }
    }

    if (value.includes('pending') || value.includes('process')) {
      return { background: '#fef3c7', color: '#b45309' }
    }

    if (value.includes('ship')) {
      return { background: '#dbeafe', color: '#1d4ed8' }
    }

    return { background: '#f1f5f9', color: '#475569' }
  }

  return (
    <div>
      <Navbar />

      <div className="home-page user-theme orders-page">

        {/* Page Header */}
        <div className="orders-header">
          <div>
            <span className="orders-label">YOUR ACCOUNT</span>
            <h1>My Orders</h1>
            <p>Track your purchases and manage your orders.</p>
          </div>

          <Link to="/products" className="orders-shop-btn">
            Continue Shopping →
          </Link>
        </div>

        {/* Order Summary */}
        {!loading && orders.length > 0 && (
          <div className="orders-summary">
            <h3>{orders.length} Orders</h3>
            <p>Your complete purchase history</p>
          </div>
        )}

        {/* Loading */}
        {loading ? (
          <div className="orders-empty">
            <div className="orders-loader"></div>
            <h3>Loading your orders...</h3>
            <p>Please wait while we fetch your order history.</p>
          </div>
        ) : orders.length === 0 ? (

          /* Empty Orders */
          <div className="orders-empty">
            <h2>No orders yet!</h2>
            <p>
              Looks like you haven't purchased anything yet.
              Explore our products and find something you love.
            </p>

            <Link to="/products" className="orders-shop-btn">
              Start Shopping →
            </Link>
          </div>

        ) : (

          /* Orders List */
          <div className="orders-list">

            {orders.map((o) => (
              <div className="order-card" key={o.id}>

                {/* Order Header */}
                <div className="order-card-header">

                  <div className="order-heading">

                    <p>
                      Placed on{' '}
                      {new Date(o.createdAt).toLocaleDateString(
                        'en-IN',
                        {
                          day: 'numeric',
                          month: 'long',
                          year: 'numeric'
                        }
                      )}
                    </p>
                  </div>

                  <span
                    className="order-status"
                    style={getStatusStyle(o.status)}
                  >
                    {o.status}
                  </span>

                </div>

                {/* Order Products */}
                <div className="order-products">

                  <h4>ORDER ITEMS</h4>

                  {o.items?.map((i, idx) => (
                    <div className="order-product" key={idx}>

                      <div className="order-product-info">
                        <Link to={`/products/${i.productId}`}>
                          {i.productName}
                        </Link>

                        <p>Quantity: {i.quantity}</p>
                      </div>

                      <div className="order-product-price">
                        ₹{formatPrice(
                          Number(i.price) * Number(i.quantity)
                        )}
                      </div>

                      <Link
                        to={`/products/${i.productId}`}
                        className="order-review-link"
                      >
                        Write a Review
                      </Link>

                    </div>
                  ))}

                </div>

                {/* NEW: Delivery address (hidden for old orders placed before addresses existed) */}
                {o.shippingLine1 && (
                  <div className="order-address">
                    <h4>DELIVERY ADDRESS</h4>
                    <p><strong>{o.shippingName}</strong> · {o.shippingPhone}</p>
                    <p>
                      {o.shippingLine1}
                      {o.shippingLine2 ? `, ${o.shippingLine2}` : ''}
                    </p>
                    <p>{o.shippingCity}, {o.shippingState} - {o.shippingPincode}</p>
                  </div>
                )}

                {/* Amount Details */}
                <div className="order-footer">

                  <div className="order-price-details">

                    <div>
                      <span>Subtotal</span>
                      <span>₹{formatPrice(o.subTotal)}</span>
                    </div>

                    {Number(o.discountAmount) > 0 && (
                      <div className="order-discount">
                        <span>
                          Discount
                          {o.couponCode ? ` (${o.couponCode})` : ''}
                        </span>

                        <span>
                          -₹{formatPrice(o.discountAmount)}
                        </span>
                      </div>
                    )}

                    <div className="order-total">
                      <strong>Total Paid</strong>
                      <strong>
                        ₹{formatPrice(o.totalAmount)}
                      </strong>
                    </div>

                  </div>

                </div>

              </div>
            ))}

          </div>
        )}

      </div>
    </div>
  )
}