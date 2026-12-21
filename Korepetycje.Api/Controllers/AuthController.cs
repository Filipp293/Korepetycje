using Korepetycje.Api.DTO;
using Korepetycje.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Caching.Memory;

namespace Korepetycje.Api.Controllers;

public class LoginAttemptState
{
    public int FailedAttempts { get; set; }
    public DateTime? LockoutEndUtc { get; set; }
    public int LockoutStage { get; set; } // 0 = brak, 1 = 5 min, 2 = 20 min, 3 = 60 min
}
public class AssignInviteCodeRequestDto
{
    public string ParentId { get; set; } = string.Empty;
    public string InviteCode { get; set; } = string.Empty;
}

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IMemoryCache _cache;
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService, IMemoryCache cache)
    {
        _authService = authService;
        _cache = cache;
    }

    // Endpoint do rejestracji użytkownika
    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequestDto request)
    {
        var result = await _authService.RegisterAsync(request);

        if (!result.Success)
        {
            return BadRequest(new { message = result.Message });
        }

        return Ok(result.Data);
    }

    // Endpoint do logowania użytkownika
    [HttpPost("login")]
    [EnableRateLimiting("LoginIpPolicy")]
    public async Task<IActionResult> Login([FromBody] LoginRequestDto request)
    {
        var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var cacheKey = $"lockout_{clientIp}_{normalizedEmail}";

        // 1. Sprawdzenie, czy kombinacja IP + Email jest aktualnie zablokowana
        if (_cache.TryGetValue(cacheKey, out LoginAttemptState? state) && state != null)
        {
            if (state.LockoutEndUtc.HasValue && state.LockoutEndUtc.Value > DateTime.UtcNow)
            {
                var remainingMinutes = Math.Ceiling((state.LockoutEndUtc.Value - DateTime.UtcNow).TotalMinutes);
                return StatusCode(StatusCodes.Status429TooManyRequests, new
                {
                    message = $"Zbyt wiele nieudanych prób. Spróbuj ponownie za {remainingMinutes} min."
                });
            }
        }

        // 2. Wywołanie Twojego serwisu z bazy MongoDB (zwraca krotkę Success, Message, Data)
        var result = await _authService.LoginAsync(request);

        if (!result.Success || result.Data == null)
        {
            // Rejestracja nieudanej próby
            state ??= new LoginAttemptState();
            state.FailedAttempts++;

            if (state.FailedAttempts >= 5)
            {
                state.LockoutStage++;
                state.FailedAttempts = 0;

                // Progresywne wydłużanie czasu blokady: 5 min -> 20 min -> 60 min
                int lockoutMinutes = state.LockoutStage switch
                {
                    1 => 5,
                    2 => 20,
                    _ => 60
                };

                state.LockoutEndUtc = DateTime.UtcNow.AddMinutes(lockoutMinutes);
                _cache.Set(cacheKey, state, TimeSpan.FromMinutes(lockoutMinutes + 60));

                return StatusCode(StatusCodes.Status429TooManyRequests, new
                {
                    message = $"Zbyt wiele nieudanych prób. Dostęp zablokowany na {lockoutMinutes} min."
                });
            }

            _cache.Set(cacheKey, state, TimeSpan.FromHours(1));

            // Zwracamy komunikat z serwisu (np. "Nieprawidłowe hasło" lub "Potwierdź e-mail")
            return Unauthorized(new { message = result.Message });
        }

        // 3. Sukces logowania - czyszczenie historii prób i zwrot obiektu AuthResponseDto do Blazora
        _cache.Remove(cacheKey);
        return Ok(result.Data);
    }

    // Endpoint do potwierdzania adresu email użytkownika
    [HttpGet("confirm-email")]
    public async Task<IActionResult> ConfirmEmail([FromQuery] string token)
    {
        var result = await _authService.ConfirmEmailAsync(token);

        if (!result.Success)
        {
            return BadRequest(new { message = result.Message });
        }

        return Ok(new { message = result.Message });
    }

    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequestDto request)
    {
        if (string.IsNullOrWhiteSpace(request.Email))
        {
            return BadRequest(new { message = "Adres e-mail jest wymagany." });
        }

        var result = await _authService.RequestPasswordResetAsync(request.Email);
        return Ok(new { message = result.Message });
    }

    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequestDto request)
    {
        if (string.IsNullOrWhiteSpace(request.Token) || string.IsNullOrWhiteSpace(request.NewPassword))
        {
            return BadRequest(new { message = "Token oraz nowe hasło są wymagane." });
        }

        var result = await _authService.ResetPasswordAsync(request.Token, request.NewPassword);
        if (!result.Success)
        {
            return BadRequest(new { message = result.Message });
        }

        if (!string.IsNullOrWhiteSpace(result.Email))
        {
            string clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            string normalizedEmail = result.Email.Trim().ToLowerInvariant();
            string cacheKey = $"lockout_{clientIp}_{normalizedEmail}";

            _cache.Remove(cacheKey);
        }

        return Ok(new { message = result.Message });
    }

    [HttpPost("assign-tutor")]
    public async Task<IActionResult> AssignTutor([FromBody] AssignInviteCodeRequestDto request)
    {
        if (string.IsNullOrWhiteSpace(request.ParentId) || string.IsNullOrWhiteSpace(request.InviteCode))
        {
            return BadRequest(new { message = "Kod zaproszenia jest wymagany." });
        }

        var result = await _authService.AssignTutorByInviteCodeAsync(request.ParentId, request.InviteCode);
        if (!result.Success)
        {
            return BadRequest(new { message = result.Message });
        }

        return Ok(new { message = result.Message, tutorId = result.TutorId });
    }

    [HttpGet("parent-tutor/{parentId}")]
    public async Task<IActionResult> GetAssignedTutor(string parentId)
    {
        var result = await _authService.GetAssignedTutorAsync(parentId);
        return Ok(new
        {
            hasTutor = result.HasTutor,
            tutorId = result.TutorId,
            tutorName = result.TutorName
        });
    }
}