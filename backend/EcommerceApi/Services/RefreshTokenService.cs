using System.Security.Cryptography;
using System.Text;
using EcommerceApi.Data;
using EcommerceApi.Models;
using Microsoft.EntityFrameworkCore;

namespace EcommerceApi.Services
{
    public record RefreshResult(User User, string RefreshToken);

    // Creates, rotates and revokes refresh tokens.
    // The database stores only a SHA-256 hash, never the token itself.
    public class RefreshTokenService
    {
        private readonly AppDbContext _db;
        private readonly IConfiguration _config;
        private readonly ILogger<RefreshTokenService> _logger;

        public RefreshTokenService(AppDbContext db, IConfiguration config, ILogger<RefreshTokenService> logger)
        {
            _db = db;
            _config = config;
            _logger = logger;
        }

        private static string NewRawToken() =>
            Convert.ToBase64String(RandomNumberGenerator.GetBytes(64))
                .Replace('+', '-').Replace('/', '_').TrimEnd('=');   // safe to send in JSON and URLs

        private static string Hash(string raw) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));

        private TimeSpan Lifetime =>
            TimeSpan.FromDays(double.Parse(_config["Jwt:RefreshTokenDays"] ?? "7"));

        // Called after a successful login / register / Google sign-in.
        public async Task<string> CreateAsync(User user)
        {
            var raw = NewRawToken();

            _db.RefreshTokens.Add(new RefreshToken
            {
                UserId = user.Id,
                TokenHash = Hash(raw),
                ExpiresAt = DateTime.UtcNow.Add(Lifetime)
            });
            await _db.SaveChangesAsync();

            return raw;
        }

        // Called when the JWT has expired. Gives back the user and a NEW refresh token,
        // and retires the old one. Returns null when the token cannot be used.
        public async Task<RefreshResult?> RotateAsync(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;

            var hash = Hash(raw);
            var token = await _db.RefreshTokens.Include(t => t.User)
                .FirstOrDefaultAsync(t => t.TokenHash == hash);

            if (token?.User == null) return null;

            if (token.RevokedAt != null)
            {
                // Just used a moment ago (two requests refreshing at once): refuse, but do not panic.
                if (token.ReplacedByTokenHash != null &&
                    DateTime.UtcNow - token.RevokedAt.Value < TimeSpan.FromSeconds(10))
                    return null;

                // An old token came back much later: it was probably stolen.
                // Revoke every active token of this user, so they have to log in again.
                _logger.LogWarning("Refresh token reuse detected for user {UserId}; revoking all tokens", token.UserId);
                var active = await _db.RefreshTokens
                    .Where(t => t.UserId == token.UserId && t.RevokedAt == null)
                    .ToListAsync();
                foreach (var t in active) t.RevokedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync();
                return null;
            }

            if (token.IsExpired) return null;

            // rotate: retire this token, issue a new one
            var newRaw = NewRawToken();
            var newHash = Hash(newRaw);

            token.RevokedAt = DateTime.UtcNow;
            token.ReplacedByTokenHash = newHash;

            _db.RefreshTokens.Add(new RefreshToken
            {
                UserId = token.UserId,
                TokenHash = newHash,
                ExpiresAt = DateTime.UtcNow.Add(Lifetime)
            });
            await _db.SaveChangesAsync();

            return new RefreshResult(token.User, newRaw);
        }

        // Called on logout.
        public async Task RevokeAsync(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return;

            var hash = Hash(raw);
            var token = await _db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash);
            if (token != null && token.RevokedAt == null)
            {
                token.RevokedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync();
            }
        }
    }
}