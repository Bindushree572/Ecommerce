// Display mode: <StarRating value={4.3} />
// Input mode:   <StarRating value={rating} onChange={setRating} />
export default function StarRating({ value = 0, onChange, size = 18 }) {
  return (
    <span className="stars" aria-label={`${value} out of 5 stars`}>
      {[1, 2, 3, 4, 5].map((s) => {
        const filled = s <= Math.round(value)
        return (
          <span
            key={s}
            className={filled ? 'star filled' : 'star'}
            style={{
              fontSize: size,
              lineHeight: 1,
              color: filled ? '#f59e0b' : '#d1d5db',
              cursor: onChange ? 'pointer' : 'default',
            }}
            onClick={onChange ? () => onChange(s) : undefined}
          >
            ★
          </span>
        )
      })}
    </span>
  )
}