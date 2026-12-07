import { useEffect, useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import axiosInstance from '../api/axiosInstance'
import Navbar from '../components/Navbar'
import toast from 'react-hot-toast'

export default function Cart() {
  const [items, setItems] = useState([])
  const [loading, setLoading] = useState(true)
  const [removingId, setRemovingId] = useState(null)
  const [selectedItems, setSelectedItems] = useState([])

  const navigate = useNavigate()

  useEffect(() => {
    loadCart()
  }, [])

  async function loadCart() {
    setLoading(true)
    try {
      const res = await axiosInstance.get('/cart')
      setItems(res.data)
    } catch (err) {
      console.error('Failed to load cart', err)
    } finally {
      setLoading(false)
    }
  }

  // Select or unselect individual product
  function handleSelectItem(cartItemId) {
    setSelectedItems((prev) =>
      prev.includes(cartItemId)
        ? prev.filter((id) => id !== cartItemId)
        : [...prev, cartItemId]
    )
  }

  // Select or unselect all products
  function handleSelectAll(checked) {
    if (checked) {
      setSelectedItems(items.map((item) => item.cartItemId))
    } else {
      setSelectedItems([])
    }
  }

  // Remove product from cart
  async function handleRemove(cartItemId) {
    setRemovingId(cartItemId)

    try {
      await axiosInstance.delete(`/cart/remove/${cartItemId}`)

      setItems((prev) => prev.filter((item) => item.cartItemId !== cartItemId))
      setSelectedItems((prev) => prev.filter((id) => id !== cartItemId))

      toast.success('Removed from cart.')
    } catch (err) {
      console.error('Failed to remove item', err)
      toast.error('Failed to remove item.')
    } finally {
      setRemovingId(null)
    }
  }

  // Get selected products
  const selectedProducts = items.filter((item) =>
    selectedItems.includes(item.cartItemId)
  )

  // Calculate total only for selected products
  const total = selectedProducts.reduce(
    (sum, item) => sum + Number(item.price) * Number(item.quantity),
    0
  )

  // Proceed to checkout with selected products
  function handleCheckout() {
    if (selectedProducts.length === 0) {
      toast.error('Please select at least one product.')
      return
    }

    navigate('/checkout', {
      state: { selectedItems: selectedProducts }
    })
  }

  return (
    <div>
      <Navbar />

      <div className="home-page user-theme">
        <h1>Your Cart</h1>

        {loading ? (
          <p>Loading...</p>
        ) : items.length === 0 ? (
          <p>Your cart is empty. Go to Products to add something.</p>
        ) : (
          <div className="panel" style={{ marginTop: 20 }}>
            <table className="product-table">
              <thead>
                <tr>
                  <th>
                    <input
                      type="checkbox"
                      checked={items.length > 0 && selectedItems.length === items.length}
                      onChange={(e) => handleSelectAll(e.target.checked)}
                    />
                    {' '}Select All
                  </th>

                  <th>Image</th>
                  <th>Product</th>
                  <th>Price</th>
                  <th>Quantity</th>
                  <th>Subtotal</th>
                  <th></th>
                </tr>
              </thead>

              <tbody>
                {items.map((item) => (
                  <tr key={item.cartItemId}>
                    <td>
                      <input
                        type="checkbox"
                        checked={selectedItems.includes(item.cartItemId)}
                        onChange={() => handleSelectItem(item.cartItemId)}
                      />
                    </td>

                    {/* the image opens the product page */}
                    <td>
                      <Link to={`/products/${item.productId}`} title={item.name}>
                        <img
                          src={item.imageUrl}
                          alt={item.name}
                          style={{
                            width: '70px',
                            height: '70px',
                            objectFit: 'cover',
                            borderRadius: '8px',
                            display: 'block'
                          }}
                        />
                      </Link>
                    </td>

                    {/* the name opens the product page too */}
                    <td>
                      <Link to={`/products/${item.productId}`} className="cart-name-link">
                        {item.name}
                      </Link>
                    </td>

                    <td>₹{Number(item.price).toLocaleString('en-IN')}</td>

                    <td>{item.quantity}</td>

                    <td>
                      ₹{(Number(item.price) * Number(item.quantity)).toLocaleString('en-IN')}
                    </td>

                    <td>
                      <button
                        className="cancel-btn"
                        onClick={() => handleRemove(item.cartItemId)}
                        disabled={removingId === item.cartItemId}
                      >
                        {removingId === item.cartItemId ? 'Removing...' : 'Remove'}
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>

            <p className="cart-total">
              Total: ₹{total.toLocaleString('en-IN')}
            </p>

            <button
              className="add-to-cart-btn"
              onClick={handleCheckout}
              style={{ marginTop: 16 }}
            >
              Proceed to Checkout
            </button>
          </div>
        )}
      </div>
    </div>
  )
}