namespace EcommerceApi.Models
{
    // One row per refresh token. Only a SHA-256 HASH of the token is stored,
    // so a leaked database does not hand out working tokens.
    public class RefreshToken
    {
        public int Id { get; set; }

        public int UserId { get; set; }
        public User? User { get; set; }

        public string TokenHash { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime ExpiresAt { get; set; }

        // set when the token is used up (rotated) or the user logs out
        public DateTime? RevokedAt { get; set; }

        // the hash of the token that replaced this one (used to detect a stolen, reused token)
        public string? ReplacedByTokenHash { get; set; }

        public bool IsExpired => DateTime.UtcNow >= ExpiresAt;
        public bool IsActive => RevokedAt == null && !IsExpired;
    }
}