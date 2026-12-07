import { useEffect, useState } from 'react'
import { Link, useLocation, useNavigate } from 'react-router-dom'
import toast from 'react-hot-toast'
import axiosInstance from '../api/axiosInstance'
import Navbar from '../components/Navbar'
import './Checkout.css'

const STORAGE_KEY = 'checkoutCartItemIds'

const EMPTY_FORM = {
  fullName: '',
  phone: '',
  line1: '',
  line2: '',
  city: '',
  state: '',
  pincode: '',
  isDefault: false,
}

// Which cart rows are being paid for?
// 1) the rows ticked on the Cart page (state.selectedItems)  2) Buy Now (state.cartItemIds)
// 3) the ids saved before a page refresh                      4) none = the whole cart
function readSelectedIds(state) {
  if (Array.isArray(state?.selectedItems) && state.selectedItems.length > 0) {
    return state.selectedItems.map((i) => i.cartItemId)
  }
  if (Array.isArray(state?.cartItemIds) && state.cartItemIds.length > 0) {
    return state.cartItemIds
  }
  try {
    const saved = JSON.parse(sessionStorage.getItem(STORAGE_KEY) || '[]')
    if (Array.isArray(saved) && saved.length > 0) return saved
  } catch { /* ignore */ }
  return []
}

// Reads the message from either our own { message } or ASP.NET's validation { errors } reply
function errorMessage(err, fallback) {
  const data = err.response?.data
  if (data?.message) return data.message
  if (data?.errors) {
    const first = Object.values(data.errors).flat()[0]
    if (first) return first
  }
  return fallback
}

export default function Checkout() {
  const navigate = useNavigate()
  const location = useLocation()

  const [selectedIds] = useState(() => readSelectedIds(location.state))
  const [items, setItems] = useState([])
  const [loading, setLoading] = useState(true)
  const [couponInput, setCouponInput] = useState('')
  const [applied, setApplied] = useState(null)      // the preview from the server, when the coupon is valid
  const [applying, setApplying] = useState(false)
  const [paying, setPaying] = useState(false)

  // ---- addresses ----
  const [addresses, setAddresses] = useState([])
  const [addressId, setAddressId] = useState(null)   // the address chosen for delivery
  const [showForm, setShowForm] = useState(false)
  const [editingId, setEditingId] = useState(null)   // null = adding a new address
  const [form, setForm] = useState(EMPTY_FORM)
  const [savingAddress, setSavingAddress] = useState(false)

  // remember the selection, so a refresh keeps the same items
  useEffect(() => {
    try {
      if (selectedIds.length > 0) sessionStorage.setItem(STORAGE_KEY, JSON.stringify(selectedIds))
    } catch { /* ignore */ }
  }, [selectedIds])

  useEffect(() => {
    axiosInstance
      .get('/cart')
      .then((res) => {
        // keep only the selected rows; with no selection, the whole cart
        const rows = selectedIds.length > 0
          ? res.data.filter((i) => selectedIds.includes(i.cartItemId))
          : res.data
        setItems(rows)
      })
      .catch(() => toast.error('Could not load your cart'))
      .finally(() => setLoading(false))
  }, [selectedIds])

  // load the saved addresses; pick the default one (the server sends it first)
  useEffect(() => {
    axiosInstance
      .get('/address')
      .then((res) => {
        setAddresses(res.data)
        if (res.data.length > 0) {
          const preferred = res.data.find((a) => a.isDefault) || res.data[0]
          setAddressId(preferred.id)
        } else {
          setShowForm(true)          // no address yet: open the form straight away
        }
      })
      .catch(() => toast.error('Could not load your addresses'))
  }, [])

  const cartItemIds = items.map((i) => i.cartItemId)
  const subTotal = items.reduce((sum, i) => sum + i.price * i.quantity, 0)
  const discount = applied ? applied.discount : 0
  const total = subTotal - discount

  // ---------------- address actions ----------------
  function setField(name, value) {
    setForm((f) => ({ ...f, [name]: value }))
  }

  function openAddForm() {
    setEditingId(null)
    setForm({ ...EMPTY_FORM, isDefault: addresses.length === 0 })
    setShowForm(true)
  }

  function openEditForm(a) {
    setEditingId(a.id)
    setForm({
      fullName: a.fullName,
      phone: a.phone,
      line1: a.line1,
      line2: a.line2 || '',
      city: a.city,
      state: a.state,
      pincode: a.pincode,
      isDefault: a.isDefault,
    })
    setShowForm(true)
  }

  function closeForm() {
    setShowForm(false)
    setEditingId(null)
    setForm(EMPTY_FORM)
  }

  async function reloadAddresses(selectId) {
    const res = await axiosInstance.get('/address')
    setAddresses(res.data)
    if (selectId) {
      setAddressId(selectId)
    } else if (!res.data.some((a) => a.id === addressId)) {
      // the chosen address is gone: fall back to the default / first one
      const preferred = res.data.find((a) => a.isDefault) || res.data[0]
      setAddressId(preferred ? preferred.id : null)
    }
    return res.data
  }

  async function saveAddress(e) {
    e.preventDefault()
    setSavingAddress(true)
    try {
      const body = {
        fullName: form.fullName,
        phone: form.phone,
        line1: form.line1,
        line2: form.line2 || null,
        city: form.city,
        state: form.state,
        pincode: form.pincode,
        isDefault: form.isDefault,
      }
      let saved
      if (editingId) {
        saved = (await axiosInstance.put(`/address/${editingId}`, body)).data
        toast.success('Address updated')
      } else {
        saved = (await axiosInstance.post('/address', body)).data
        toast.success('Address added')
      }
      await reloadAddresses(saved.id)    // select the address that was just saved
      closeForm()
    } catch (err) {
      toast.error(errorMessage(err, 'Could not save the address'))
    } finally {
      setSavingAddress(false)
    }
  }

  async function deleteAddress(id) {
    if (!window.confirm('Delete this address?')) return
    try {
      await axiosInstance.delete(`/address/${id}`)
      toast.success('Address deleted')
      const list = await reloadAddresses()
      if (list.length === 0) openAddForm()
    } catch (err) {
      toast.error(errorMessage(err, 'Could not delete the address'))
    }
  }

  // ---------------- coupon + pay ----------------
  async function applyCoupon() {
    if (!couponInput.trim()) return
    setApplying(true)
    try {
      // the preview is calculated on the selected items only
      const res = await axiosInstance.post('/coupon/validate', { code: couponInput, cartItemIds })
      if (res.data.valid) {
        setApplied(res.data)
        toast.success(res.data.message)
      } else {
        setApplied(null)
        toast.error(res.data.message)
      }
    } catch (err) {
      toast.error(err.response?.data?.message || 'Could not check the coupon')
    } finally {
      setApplying(false)
    }
  }

  function removeCoupon() {
    setApplied(null)
    setCouponInput('')
  }

  async function handlePayNow() {
    if (!addressId) {
      toast.error('Please select a delivery address')
      return
    }
    setPaying(true)
    try {
      // the server prices the selected cart rows again and re-checks the coupon:
      // it never trusts the numbers on this page.
      // It also copies the chosen address onto the order.
      const res = await axiosInstance.post('/order/create', {
        couponCode: applied ? applied.code : null,
        cartItemIds,
        addressId,
      })
      const { razorpayOrderId, keyId, amountInPaise } = res.data

      const options = {
        key: keyId,
        amount: amountInPaise,
        currency: 'INR',
        name: 'Ecommerce App',
        order_id: razorpayOrderId,
        handler: async function (response) {   // Razorpay calls this after a successful payment
          try {
            await axiosInstance.post('/order/verify', {
              razorpayOrderId: response.razorpay_order_id,
              razorpayPaymentId: response.razorpay_payment_id,
              razorpaySignature: response.razorpay_signature,
            })
            try { sessionStorage.removeItem(STORAGE_KEY) } catch { /* ignore */ }
            toast.success('Order placed successfully!')
            navigate('/orders')
          } catch (err) {
            toast.error(err.response?.data?.message || 'Payment verification failed')
          }
        },
        modal: { ondismiss: () => toast('Payment cancelled') },   // runs if the user closes the popup without paying
        theme: { color: '#4f46e5' },
      }
      new window.Razorpay(options).open()
    } catch (err) {
      toast.error(err.response?.data?.message || 'Could not start checkout')
    } finally {
      setPaying(false)
    }
  }

  return (
    <div>
      <Navbar />
      <div className="home-page user-theme">
        <h1 className="co-title">Checkout</h1>

        {loading ? (
          <p>Loading...</p>
        ) : items.length === 0 ? (
          <p>No items selected. <Link to="/cart">Back to your cart</Link></p>
        ) : (
          <div className="checkout-panel co-panel">
            {/* ---------- delivery address ---------- */}
            <section className="co-section">
              <div className="co-section-head">
                <h2>Delivery address</h2>
                {!showForm && (
                  <button type="button" className="co-link-btn" onClick={openAddForm}>
                    + Add new address
                  </button>
                )}
              </div>

              {addresses.length > 0 && (
                <div className="co-address-list">
                  {addresses.map((a) => (
                    <label
                      key={a.id}
                      className={`co-address ${addressId === a.id ? 'selected' : ''}`}
                    >
                      <input
                        type="radio"
                        name="address"
                        checked={addressId === a.id}
                        onChange={() => setAddressId(a.id)}
                      />
                      <div className="co-address-body">
                        <div className="co-address-top">
                          <strong>{a.fullName}</strong>
                          {a.isDefault && <span className="co-default-tag">Default</span>}
                        </div>
                        <p>
                          {a.line1}{a.line2 ? `, ${a.line2}` : ''}
                        </p>
                        <p>{a.city}, {a.state} - {a.pincode}</p>
                        <p className="co-phone">Phone: {a.phone}</p>
                        <div className="co-address-actions">
                          <button type="button" className="co-link-btn" onClick={() => openEditForm(a)}>
                            Edit
                          </button>
                          <button type="button" className="co-link-btn danger" onClick={() => deleteAddress(a.id)}>
                            Delete
                          </button>
                        </div>
                      </div>
                    </label>
                  ))}
                </div>
              )}

              {showForm && (
                <form className="co-form" onSubmit={saveAddress}>
                  <h3>{editingId ? 'Edit address' : 'New address'}</h3>

                  <div className="co-grid">
                    <div className="co-field">
                      <label>Full name</label>
                      <input
                        value={form.fullName}
                        onChange={(e) => setField('fullName', e.target.value)}
                        maxLength={100}
                        required
                      />
                    </div>
                    <div className="co-field">
                      <label>Mobile number</label>
                      <input
                        value={form.phone}
                        onChange={(e) => setField('phone', e.target.value.replace(/\D/g, '').slice(0, 10))}
                        inputMode="numeric"
                        placeholder="10-digit number"
                        required
                      />
                    </div>
                    <div className="co-field co-full">
                      <label>Address line 1</label>
                      <input
                        value={form.line1}
                        onChange={(e) => setField('line1', e.target.value)}
                        placeholder="House no., building, street"
                        maxLength={200}
                        required
                      />
                    </div>
                    <div className="co-field co-full">
                      <label>Address line 2 (optional)</label>
                      <input
                        value={form.line2}
                        onChange={(e) => setField('line2', e.target.value)}
                        placeholder="Area, landmark"
                        maxLength={200}
                      />
                    </div>
                    <div className="co-field">
                      <label>City</label>
                      <input
                        value={form.city}
                        onChange={(e) => setField('city', e.target.value)}
                        maxLength={80}
                        required
                      />
                    </div>
                    <div className="co-field">
                      <label>State</label>
                      <input
                        value={form.state}
                        onChange={(e) => setField('state', e.target.value)}
                        maxLength={80}
                        required
                      />
                    </div>
                    <div className="co-field">
                      <label>Pincode</label>
                      <input
                        value={form.pincode}
                        onChange={(e) => setField('pincode', e.target.value.replace(/\D/g, '').slice(0, 6))}
                        inputMode="numeric"
                        placeholder="6-digit pincode"
                        required
                      />
                    </div>
                  </div>

                  <label className="co-check">
                    <input
                      type="checkbox"
                      checked={form.isDefault}
                      onChange={(e) => setField('isDefault', e.target.checked)}
                    />
                    Make this my default address
                  </label>

                  <div className="co-form-actions">
                    <button type="submit" className="co-btn primary" disabled={savingAddress}>
                      {savingAddress ? 'Saving...' : editingId ? 'Update address' : 'Save address'}
                    </button>
                    {addresses.length > 0 && (
                      <button type="button" className="co-btn ghost" onClick={closeForm}>
                        Cancel
                      </button>
                    )}
                  </div>
                </form>
              )}
            </section>

            {/* ---------- items ---------- */}
            <section className="co-section">
              <h2>Order summary</h2>
              <ul className="checkout-items">
                {items.map((i) => (
                  <li key={i.cartItemId}>
                    {i.name} × {i.quantity}
                    <span>₹{(i.price * i.quantity).toLocaleString()}</span>
                  </li>
                ))}
              </ul>

              <div className="coupon-row">
                <input
                  placeholder="Coupon code"
                  value={couponInput}
                  onChange={(e) => setCouponInput(e.target.value)}
                  disabled={!!applied}
                />
                {applied ? (
                  <button className="cancel-btn" onClick={removeCoupon}>Remove</button>
                ) : (
                  <button className="edit-btn" onClick={applyCoupon} disabled={applying}>
                    {applying ? 'Checking...' : 'Apply'}
                  </button>
                )}
              </div>

              <div className="price-lines">
                <p><span>Subtotal</span><span>₹{subTotal.toLocaleString()}</span></p>
                {applied && (
                  <p className="discount-line">
                    <span>Discount ({applied.code})</span>
                    <span>-₹{discount.toLocaleString()}</span>
                  </p>
                )}
                <p className="total-line"><span>Total</span><span>₹{total.toLocaleString()}</span></p>
              </div>
            </section>

            <button
              className="add-to-cart-btn co-pay"
              onClick={handlePayNow}
              disabled={paying || !addressId}
            >
              {paying ? 'Starting...' : `Pay ₹${total.toLocaleString()}`}
            </button>
            {!addressId && (
              <p className="co-pay-hint">Add or select a delivery address to continue.</p>
            )}
          </div>
        )}
      </div>
    </div>
  )
}