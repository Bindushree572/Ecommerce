import { useEffect, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import toast from 'react-hot-toast'
import axiosInstance from '../api/axiosInstance'
import { useAuth } from '../context/AuthContext'
import Navbar from '../components/Navbar'
import ReviewSection from '../components/ReviewSection'
import StarRating from '../components/StarRating'
import './ProductDetail.css'

export default function ProductDetail() {
  const { id } = useParams()                       // the 5 in /products/5
  const navigate = useNavigate()
  const { user } = useAuth()
  const isCustomer = user?.role === 'User'         // only customers have a wishlist and a cart
  const [inWishlist, setInWishlist] = useState(false)
  const [wishBusy, setWishBusy] = useState(false)
  const [cartRow, setCartRow] = useState(null)     // this product's row in the cart, or null
  const [product, setProduct] = useState(null)
  const [related, setRelated] = useState([])
  const [loading, setLoading] = useState(true)
  const [notFound, setNotFound] = useState(false)
  const [quantity, setQuantity] = useState(1)
  const [adding, setAdding] = useState(false)
  const [buying, setBuying] = useState(false)

  const inCart = !!cartRow

  // Runs on first load AND whenever the id in the URL changes (clicking a related product)
  useEffect(() => {
    let cancelled = false            // ignore answers that arrive after the user already moved on
    setLoading(true)
    setNotFound(false)
    setQuantity(1)
    setCartRow(null)
    window.scrollTo(0, 0)

    axiosInstance
      .get(`/product/${id}`)
      .then((res) => { if (!cancelled) setProduct(res.data) })
      .catch(() => { if (!cancelled) { setProduct(null); setNotFound(true) } })
      .finally(() => { if (!cancelled) setLoading(false) })

    axiosInstance
      .get(`/product/${id}/related`, { params: { count: 6 } })
      .then((res) => { if (!cancelled) setRelated(res.data) })
      .catch(() => { if (!cancelled) setRelated([]) })   // recommendations are optional

    if (isCustomer) {
      // Is this product already on the customer's wishlist?
      axiosInstance
        .get('/wishlist')
        .then((res) => { if (!cancelled) setInWishlist(res.data.some((w) => w.productId === Number(id))) })
        .catch(() => { if (!cancelled) setInWishlist(false) })

      // Is this product already in the customer's cart?
      axiosInstance
        .get('/cart')
        .then((res) => {
          if (!cancelled) setCartRow(res.data.find((i) => i.productId === Number(id)) || null)
        })
        .catch(() => { if (!cancelled) setCartRow(null) })
    }

    return () => { cancelled = true }
  }, [id, isCustomer])

  // A SignalR restock message arrived: refresh this product's stock without a page reload.
  useEffect(() => {
    function refresh() {
      axiosInstance.get(`/product/${id}`).then((res) => setProduct(res.data)).catch(() => {})
    }
    window.addEventListener('stock-updated', refresh)
    return () => window.removeEventListener('stock-updated', refresh)
  }, [id])

  // Heart click: add to the wishlist, or remove if it is already there
  async function toggleWishlist() {
    setWishBusy(true)
    try {
      if (inWishlist) {
        await axiosInstance.delete(`/wishlist/${product.id}`)
        setInWishlist(false)
        toast.success('Removed from wishlist')
      } else {
        await axiosInstance.post('/wishlist', { productId: product.id })
        setInWishlist(true)
        toast.success(product.quantity > 0 ? 'Added to wishlist' : "Added to wishlist - we'll tell you when it's back!")
      }
    } catch (err) {
      toast.error(err.response?.data?.message || 'Wishlist update failed')
    } finally {
      setWishBusy(false)
    }
  }

  function changeQuantity(delta) {
    setQuantity((q) => Math.min(product.quantity, Math.max(1, q + delta)))
  }

  async function handleAddToCart() {
    if (product.quantity <= 0) {
      toast.error('Out of stock')
      return
    }
    setAdding(true)
    try {
      await axiosInstance.post('/cart/add', { productId: product.id, quantity })

      // find the new cart row, so the button can switch to "Go to Cart"
      const cart = await axiosInstance.get('/cart')
      setCartRow(cart.data.find((i) => i.productId === product.id) || null)

      toast.success('Added to cart!')
    } catch (err) {
      toast.error(err.response?.data?.message || 'Failed to add')
    } finally {
      setAdding(false)
    }
  }

  // Buy now: go straight to checkout with this product.
  // Already in the cart: use that row as it is. Not in the cart yet: add it first.
  async function handleBuyNow() {
    if (product.quantity <= 0) {
      toast.error('Out of stock')
      return
    }
    setBuying(true)
    try {
      let row = cartRow

      if (!row) {
        await axiosInstance.post('/cart/add', { productId: product.id, quantity })
        const cart = await axiosInstance.get('/cart')
        row = cart.data.find((i) => i.productId === product.id) || null
        setCartRow(row)
      }

      const ids = row ? [row.cartItemId] : []
      try { sessionStorage.setItem('checkoutCartItemIds', JSON.stringify(ids)) } catch { /* ignore */ }

      navigate('/checkout', { state: { cartItemIds: ids } })
    } catch (err) {
      toast.error(err.response?.data?.message || 'Could not start checkout')
    } finally {
      setBuying(false)
    }
  }

  return (
    <div>
      <Navbar />
      <div className="home-page user-theme">
        <Link to="/products" className="back-link">← Back to products</Link>

        {loading ? (
          <p>Loading...</p>
        ) : notFound || !product ? (
          <p>This product does not exist.</p>
        ) : (
          <>
            <div className="detail-layout">
              <div className="detail-image">
                {product.imageUrl ? (
                  <img src={product.imageUrl} alt={product.name} />
                ) : (
                  <div className="product-image-placeholder">No image</div>
                )}

                {/* Heart toggle, customers only */}
                {isCustomer && (
                  <button
                    type="button"
                    className={`wishlist-heart ${inWishlist ? 'active' : ''}`}
                    onClick={toggleWishlist}
                    disabled={wishBusy}
                    aria-label={inWishlist ? 'Remove from wishlist' : 'Add to wishlist'}
                    title={inWishlist ? 'Remove from wishlist' : 'Add to wishlist'}
                  >
                    <svg viewBox="0 0 24 24" width="22" height="22">
           
                      <path
                        d="M12 21s-7.5-4.6-9.6-9.2C.9 8.4 2.7 4.5 6.4 4.5c2.1 0 3.8 1.2 5.6 3.2 1.8-2 3.5-3.2 5.6-3.2 3.7 0 5.5 3.9 4 7.3C19.5 16.4 12 21 12 21z"
                        fill={inWishlist ? '#e11d48' : 'none'}
                        stroke={inWishlist ? '#e11d48' : '#555'}
                        strokeWidth="2"
                        strokeLinejoin="round"
                      />
                    </svg>
                  </button>
                )}
              </div>

              <div className="detail-info">
                <h1>{product.name}</h1>

                {product.reviewCount > 0 && (
                  <p className="product-rating">
                    <StarRating value={product.averageRating} size={18} />
                    <span className="num">{product.averageRating}</span>
                    <span className="num num-soft">
                      ({product.reviewCount} {product.reviewCount === 1 ? 'review' : 'reviews'})
                    </span>
                  </p>
                )}

                {product.category && <p className="product-category">{product.category}</p>}

                <p className="detail-price">₹{product.price.toLocaleString()}</p>

                <p className={`product-stock ${product.quantity > 0 ? 'stock-in' : 'stock-out'}`}>
                  {product.quantity > 0
                    ? <>In stock: <span className="num">{product.quantity}</span></>
                    : 'Out of stock'}
                </p>

                <p className="detail-desc">{product.description}</p>

                <div className="detail-actions">
                  {/* the quantity stepper only shows while the product is not in the cart yet */}
                  {!inCart && (
                    <div className="qty-stepper">
                      <button onClick={() => changeQuantity(-1)}>-</button>
                      <span className="num">{quantity}</span>
                      <button
                        onClick={() => changeQuantity(1)}
                        disabled={quantity >= product.quantity}
                      >
                        +
                      </button>
                    </div>
                  )}

                  {inCart ? (
                    <button
                      className="add-to-cart-btn"
                      onClick={() => navigate('/cart')}
                      disabled={buying}
                    >
                      Go to Cart
                    </button>
                  ) : (
                    <button
                      className="add-to-cart-btn"
                      onClick={handleAddToCart}
                      disabled={adding || buying || product.quantity <= 0}
                    >
                      {product.quantity <= 0 ? 'Out of Stock' : adding ? 'Adding...' : 'Add to Cart'}
                    </button>
                  )}

                  <button
                    className="buy-now-btn"
                    onClick={handleBuyNow}
                    disabled={adding || buying || product.quantity <= 0}
                  >
                    {buying ? 'Please wait...' : 'Buy Now'}
                  </button>
                </div>

                {inCart && (
                  <p className="in-cart-note">
                    This product is already in your cart ({cartRow.quantity} {cartRow.quantity === 1 ? 'item' : 'items'}).
                  </p>
                )}
              </div>
            </div>

            {related.length > 0 && (
              <>
                <h2 className="related-title">More in {product.category}</h2>
                <div className="product-grid">
                  {related.map((r) => (
                    <Link to={`/products/${r.id}`} className="product-card card-link" key={r.id}>
                      <div className="product-image-wrap">
                        {r.imageUrl ? (
                          <img src={r.imageUrl} alt={r.name} className="product-image" />
                        ) : (
                          <div className="product-image-placeholder">No image</div>
                        )}
                      </div>
                      <h3>{r.name}</h3>
                      <p className="product-price">₹{r.price.toLocaleString()}</p>
                      <p className="product-stock">Stock: <span className="num">{r.quantity}</span></p>
                    </Link>
                  ))}
                </div>
              </>
            )}

            <ReviewSection productId={id} />
          </>
        )}
      </div>
    </div>
  )
}