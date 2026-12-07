using EcommerceApi.DTOs;
using EcommerceApi.Services;
using Microsoft.AspNetCore.Mvc;
using EcommerceApi.Services.Logging;
using Microsoft.AspNetCore.RateLimiting;

namespace EcommerceApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]   // becomes /api/auth
    public class AuthController : ControllerBase
    {
        private readonly IAuthService _authService;
        private readonly IApplicationLogger _appLogger;

        public AuthController(IAuthService authService, IApplicationLogger appLogger)
        {
            _authService = authService;
            _appLogger = appLogger;
        }

        // POST /api/auth/register
        [HttpPost("register")]
        public async Task<IActionResult> Register(RegisterDto dto)
        {
            var result = await _authService.RegisterAsync(dto);
            if (result == null)
                return BadRequest(new { message = "Email is already registered." });

            return Ok(result);
        }

        // POST /api/auth/login
        [EnableRateLimiting("login")]
        [HttpPost("login")]
        public async Task<IActionResult> Login(LoginDto dto)
        {
            var result = await _authService.LoginAsync(dto);
            if (result == null)
                return Unauthorized(new { message = "Invalid email or password." });

            return Ok(result);
        }

        [HttpPost("google-login")]
        public async Task<IActionResult> GoogleLogin(GoogleLoginDto dto)
        {
            var result = await _authService.GoogleLoginAsync(dto.IdToken);
            if (result == null)
                return Unauthorized(new { message = "Google sign-in failed." });

            return Ok(result);
        }

        // POST /api/auth/refresh   { refreshToken }
        // The JWT has expired: swap the refresh token for a new JWT and a new refresh token.
        // No [Authorize] here, because the JWT is exactly what has expired.
        [EnableRateLimiting("login")]
        [HttpPost("refresh")]
        public async Task<IActionResult> Refresh(RefreshRequestDto dto)
        {
            var result = await _authService.RefreshAsync(dto.RefreshToken);
            if (result == null)
                return Unauthorized(new { message = "Session expired. Please log in again." });

            return Ok(result);
        }

        // POST /api/auth/logout   { refreshToken }
        // The refresh token stops working. Always answers OK, so it can never block a logout.
        [HttpPost("logout")]
        public async Task<IActionResult> Logout(RefreshRequestDto dto)
        {
            await _authService.LogoutAsync(dto.RefreshToken);
            return Ok(new { message = "Logged out." });
        }
    }
}