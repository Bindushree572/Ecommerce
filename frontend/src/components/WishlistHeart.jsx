export default function WishlistHeart({ active, busy, onClick }) {
  return (
    <button
      type="button"
      className={`wishlist-heart ${active ? 'active' : ''}`}
      onClick={onClick}
      disabled={busy}
      aria-label={active ? 'Remove from wishlist' : 'Add to wishlist'}
      title={active ? 'Remove from wishlist' : 'Add to wishlist'}
    >
      <svg viewBox="0 0 24 24" width="20" height="20">
        <path
          d="M12 21s-7.5-4.6-9.6-9.2C.9 8.4 2.7 4.5 6.4 4.5c2.1 0 3.8 1.2 5.6 3.2 1.8-2 3.5-3.2 5.6-3.2 3.7 0 5.5 3.9 4 7.3C19.5 16.4 12 21 12 21z"
          fill={active ? '#e11d48' : 'none'}
          stroke={active ? '#e11d48' : '#555'}
          strokeWidth="2"
          strokeLinejoin="round"
        />
      </svg>
    </button>
  )
}