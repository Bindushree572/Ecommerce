import { useEffect, useState } from 'react'
import toast from 'react-hot-toast'
import axiosInstance from '../api/axiosInstance'
import StarRating from '../components/StarRating'

const AVATAR_COLORS = ['#4f46e5', '#0891b2', '#16a34a', '#d97706', '#db2777', '#7c3aed']

// "Christina Perry" -> "CP"
function initials(name = '') {
  const parts = name.trim().split(/\s+/).filter(Boolean)
  if (parts.length === 0) return '?'
  const first = parts[0][0]
  const last = parts.length > 1 ? parts[parts.length - 1][0] : ''
  return (first + last).toUpperCase()
}

// same name always gets the same colour
function avatarColor(name = '') {
  let h = 0
  for (const ch of name) h = (h * 31 + ch.charCodeAt(0)) % 997
  return AVATAR_COLORS[h % AVATAR_COLORS.length]
}

function formatDate(value) {
  return new Date(value).toLocaleDateString('en-IN', { day: 'numeric', month: 'short', year: 'numeric' })
}

export default function ReviewSection({ productId }) {
  const [data, setData] = useState(null)
  const [page, setPage] = useState(1)
  const [rating, setRating] = useState(5)
  const [comment, setComment] = useState('')
  const [saving, setSaving] = useState(false)
  const [editing, setEditing] = useState(false)   // NEW: true while the customer edits their own review

  function load() {
    axiosInstance
      .get(`/review/product/${productId}`, { params: { pageNumber: page, pageSize: 5 } })
      .then((res) => setData(res.data))
      .catch(() => setData(null))
  }

  useEffect(() => { setPage(1); setRating(5); setComment(''); setEditing(false) }, [productId])
  useEffect(() => { load() }, [productId, page])

  // Submit a new review, or save changes when editing.
  async function submit(e) {
    e.preventDefault()
    setSaving(true)
    try {
      if (editing) {
        await axiosInstance.put(`/review/${data.myReview.id}`, { rating, comment })
        toast.success('Review updated')
      } else {
        await axiosInstance.post('/review', { productId: Number(productId), rating, comment })
        toast.success('Thanks for your review!')
      }
      setEditing(false)
      setComment('')
      setRating(5)
      load()
    } catch (err) {
      toast.error(err.response?.data?.message || 'Could not save review')
    } finally {
      setSaving(false)
    }
  }

  // NEW: fill the form with the existing review and switch to edit mode
  function startEdit() {
    setRating(data.myReview.rating)
    setComment(data.myReview.comment)
    setEditing(true)
  }

  // NEW: leave edit mode and clear the form
  function cancelEdit() {
    setEditing(false)
    setComment('')
    setRating(5)
  }

  // NEW: delete my own review
  async function remove(id) {
    if (!window.confirm('Delete your review?')) return
    try {
      await axiosInstance.delete(`/review/${id}`)
      toast.success('Review deleted')
      setEditing(false)
      load()
    } catch (err) {
      toast.error(err.response?.data?.message || 'Could not delete review')
    }
  }

  if (!data) return null
  const { summary, reviews, canReview, myReview } = data

  return (
    <div className="rv-card" id="reviews">
      {/* tab header */}
      <div className="rv-tabs">
        <span className="rv-tab active">
          Reviews{summary.count > 0 ? ` (${summary.count})` : ''}
        </span>
      </div>

      <div className="rv-body">
        {/* LEFT: the reviews (a new review shows up straight away) */}
        <div className="rv-list">
          {reviews.items.length === 0 ? (
            <p className="rv-empty">No reviews yet. Be the first to review this product.</p>
          ) : (
            reviews.items.map((r) => (
              <div className="rv-item" key={r.id}>
                <div className="rv-user">
                  <div className="rv-avatar" style={{ background: avatarColor(r.userName) }}>
                    {initials(r.userName)}
                  </div>
                  <div className="rv-user-name">{r.userName}</div>
                  <div className="rv-date">{formatDate(r.createdAt)}</div>
                </div>

                <div className="rv-content">
                  <StarRating value={r.rating} size={16} />
                  {r.comment && <p className="rv-comment">{r.comment}</p>}
                  <div className="rv-foot">
                    <span className="rv-verified">✓ Verified purchase</span>

                    {/* NEW: only on the customer's own review */}
                    {r.isMine && !editing && (
                      <span className="rv-actions">
                        <button type="button" className="rv-btn" onClick={startEdit}>Edit</button>
                        <button type="button" className="rv-btn danger" onClick={() => remove(r.id)}>Delete</button>
                      </span>
                    )}
                  </div>
                </div>
              </div>
            ))
          )}

          {reviews.totalPages > 1 && (
            <div className="rv-pager">
              <button type="button" onClick={() => setPage((p) => Math.max(1, p - 1))} disabled={page <= 1}>«</button>
              <span>Page {page} of {reviews.totalPages}</span>
              <button type="button" onClick={() => setPage((p) => Math.min(reviews.totalPages, p + 1))} disabled={page >= reviews.totalPages}>»</button>
            </div>
          )}
        </div>

        {/* RIGHT: average rating panel */}
        <aside className="rv-summary">
          <h3>Average rating</h3>
          {summary.count === 0 ? (
            <p className="rv-empty">No ratings yet.</p>
          ) : (
            <>
              <div className="rv-average">
                <span className="rv-average-number">{Number(summary.average).toFixed(1)}</span>
                <span className="rv-average-out">/5</span>
              </div>
              <StarRating value={summary.average} size={22} />
              <p className="rv-count">Based on {summary.count} review{summary.count === 1 ? '' : 's'}</p>

              <div className="rv-bars">
                {[5, 4, 3, 2, 1].map((star) => {
                  const count = summary.breakdown[star - 1]
                  const pct = (count / summary.count) * 100
                  return (
                    <div className="rv-bar-row" key={star}>
                      <span className="rv-bar-label">{star} star</span>
                      <div className="rv-bar"><div className="rv-bar-fill" style={{ width: `${pct}%` }} /></div>
                      <span className="rv-bar-count">{count}</span>
                    </div>
                  )
                })}
              </div>
            </>
          )}
        </aside>
      </div>

      {/* the form: a new review (customers who bought it and have not reviewed yet) OR editing my own review */}
      {canReview || editing ? (
        <form className="rv-form" onSubmit={submit}>
          <h3>{editing ? 'Edit your review' : 'Write a review'}</h3>
          <div className="rv-form-stars">
            <span>Your rating</span>
            <StarRating value={rating} onChange={setRating} size={28} />
          </div>
          <textarea
            placeholder="What did you think of this product?"
            value={comment}
            maxLength={1000}
            onChange={(e) => setComment(e.target.value)}
          />
          <div className="rv-form-foot">
            <span className="rv-counter">{comment.length}/1000</span>
            <div className="rv-form-buttons">
              {editing && (
                <button type="button" className="rv-btn" onClick={cancelEdit}>Cancel</button>
              )}
              <button className="rv-btn primary" disabled={saving}>
                {saving ? 'Saving...' : editing ? 'Update review' : 'Submit review'}
              </button>
            </div>
          </div>
        </form>
      ) : (
        !myReview && <p className="rv-hint">Only customers who bought this product can review it.</p>
      )}
    </div>
  )
}