import { useEffect, useState } from 'react'
import axiosInstance from '../api/axiosInstance'
import Navbar from '../components/Navbar'
import StarRating from '../components/StarRating'
import WishlistHeart from '../components/WishlistHeart'
import { useAuth } from '../context/AuthContext'
import toast from 'react-hot-toast'
import { getPageNumbers } from '../utils/pagination'
import { Link } from 'react-router-dom'
import './Products.css'

export default function Products() {
  const { user } = useAuth()
  const isCustomer = user?.role === 'User'            // only customers have a wishlist

  const [products, setProducts] = useState([])
  const [categories, setCategories] = useState([])
  const [loading, setLoading] = useState(true)
  const [wishlistIds, setWishlistIds] = useState(new Set()) // ids of wishlisted products
  const [wishBusyId, setWishBusyId] = useState(null)

  // Search + filter state
  const [searchTerm, setSearchTerm] = useState('')
  const [minPrice, setMinPrice] = useState('')
  const [maxPrice, setMaxPrice] = useState('')
  const [category, setCategory] = useState('')
  const [inStockOnly, setInStockOnly] = useState(false)

  const [pageNumber, setPageNumber] = useState(1)
  const [totalPages, setTotalPages] = useState(1)
  const pageSize = 12

  // Load the category dropdown options once, on page load
  useEffect(() => {
    axiosInstance
      .get('/product/categories')
      .then((res) => setCategories(res.data))
      .catch(() => setCategories([]))
  }, [])

  // Load which products are already in this customer's wishlist (so hearts start filled)
  useEffect(() => {
    if (!isCustomer) return
    axiosInstance
      .get('/wishlist')
      .then((res) => setWishlistIds(new Set(res.data.map((w) => w.productId))))
      .catch(() => setWishlistIds(new Set()))
  }, [isCustomer])

  // Re-fetch the product list whenever any search/filter value changes
  useEffect(() => {
    loadProducts()
  }, [searchTerm, minPrice, maxPrice, category, inStockOnly, pageNumber])

  function loadProducts() {
    setLoading(true)
    axiosInstance
      .get('/product', {
        params: {
          search: searchTerm || undefined,
          minPrice: minPrice || undefined,
          maxPrice: maxPrice || undefined,
          category: category || undefined,
          inStockOnly: inStockOnly || undefined,
          pageNumber,
          pageSize,
        },
      })
      .then((res) => {
        setProducts(res.data.items)
        setTotalPages(res.data.totalPages)
      })
      .finally(() => setLoading(false))
  }

  // Heart click: add to wishlist, or remove if already there
  async function toggleWishlist(product) {
    const alreadyIn = wishlistIds.has(product.id)
    setWishBusyId(product.id)
    try {
      if (alreadyIn) {
        await axiosInstance.delete(`/wishlist/${product.id}`)
        toast.success('Removed from wishlist')
      } else {
        await axiosInstance.post('/wishlist', { productId: product.id })
        toast.success(
          product.quantity > 0 ? 'Added to wishlist' : "Added to wishlist - we'll tell you when it's back!"
        )
      }
      setWishlistIds((prev) => {
        const next = new Set(prev)
        if (alreadyIn) next.delete(product.id)
        else next.add(product.id)
        return next
      })
    } catch (err) {
      toast.error(err.response?.data?.message || 'Wishlist update failed')
    } finally {
      setWishBusyId(null)
    }
  }

  function clearFilters() {
    setSearchTerm('')
    setMinPrice('')
    setMaxPrice('')
    setCategory('')
    setInStockOnly(false)
    setPageNumber(1)
  }
  return (
    <div>
      <Navbar />
      <div className="home-page user-theme">
        <h1>Products</h1>

        <input
          type="text"
          placeholder="Search products..."
          value={searchTerm}
          onChange={(e) => { setSearchTerm(e.target.value); setPageNumber(1) }}
          className="search-input"
        />

        <div className="filter-bar">
          <input
            type="number"
            placeholder="Min price"
            value={minPrice}
            onChange={(e) => { setMinPrice(e.target.value); setPageNumber(1) }}
          />
          <input
            type="number"
            placeholder="Max price"
            value={maxPrice}
            onChange={(e) => { setMaxPrice(e.target.value); setPageNumber(1) }}
          />

          <select value={category} onChange={(e) => { setCategory(e.target.value); setPageNumber(1) }}>
            <option value="">All categories</option>
            {categories.map((c) => (
              <option key={c} value={c}>
                {c}
              </option>
            ))}
          </select>

          <label className="checkbox-label">
            <input
              type="checkbox"
              checked={inStockOnly}
              onChange={(e) => { setInStockOnly(e.target.checked); setPageNumber(1) }}
            />
            In stock only
          </label>

          <button className="cancel-btn" onClick={clearFilters}>
            Clear filters
          </button>
        </div>

        {loading ? (
          <p>Loading...</p>
        ) : products.length === 0 ? (
          <p>No products match your search/filters.</p>
        ) : (
          <div className="product-grid">
            {products.map((p) => (
              <div className="product-card" key={p.id}>
                {/* Heart in the top-right corner of the card, customers only */}
                {isCustomer && (
                  <WishlistHeart
                    active={wishlistIds.has(p.id)}
                    busy={wishBusyId === p.id}
                    onClick={() => toggleWishlist(p)}
                  />
                )}

                {/* the whole card opens the product page, where the customer adds it to the cart */}
                <Link to={`/products/${p.id}`} className="card-link">
                  <div className="product-image-wrap">
                    {p.imageUrl ? (
                      <img src={p.imageUrl} alt={p.name} className="product-image" />
                    ) : (
                      <div className="product-image-placeholder">No image</div>
                    )}
                  </div>
                  <h3>{p.name}</h3>
                  {p.reviewCount > 0 && (
                    <p className="product-rating">
                      <StarRating value={p.averageRating} size={14} />
                      <span className="num">{p.averageRating}</span>
                      <span className="num num-soft">({p.reviewCount})</span>
                    </p>
                  )}
                  {p.category && <p className="product-category">{p.category}</p>}
                  <p className="product-desc">{p.description}</p>
                  <p className="product-price">₹{p.price.toLocaleString()}</p>
                  <p className="product-stock">
                    {p.quantity > 0 ? <>Stock: <span className="num">{p.quantity}</span></> : 'Out of stock'}
                  </p>
                </Link>
              </div>
            ))}
          </div>
        )}
        {totalPages > 1 && (
          <div className="pagination-bar">
            <button
              onClick={() => setPageNumber((p) => Math.max(1, p - 1))}
              disabled={pageNumber <= 1}
            >
              «
            </button>

            {getPageNumbers(pageNumber, totalPages).map((page, index) =>
              page === '...' ? (
                <span key={`ellipsis-${index}`} className="pagination-ellipsis">...</span>
              ) : (
                <button
                  key={page}
                  className={page === pageNumber ? 'pagination-active' : ''}
                  onClick={() => setPageNumber(page)}
                >
                  {page}
                </button>
              )
            )}

            <button
              onClick={() => setPageNumber((p) => Math.min(totalPages, p + 1))}
              disabled={pageNumber >= totalPages}
            >
              »
            </button>
          </div>
        )}
      </div>
    </div>
  )
}