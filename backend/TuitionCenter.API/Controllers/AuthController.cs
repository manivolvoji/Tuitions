using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;
using TuitionManagement.API.BAL;
using TuitionManagement.API.Contracts;

namespace TuitionManagement.API.Controllers;

[Route("api/auth")]
public sealed class AuthController(AuthService auth) : ApiControllerBase
{
    [HttpPost("login")]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken cancellationToken) =>
        Respond(await auth.Login(request, HttpContext.Connection.RemoteIpAddress?.ToString(), cancellationToken));

    [AllowAnonymous]
    [HttpPost("refresh-token")]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Refresh([FromBody] RefreshTokenRequest request, CancellationToken ct) => Respond(await auth.Refresh(request.RefreshToken, HttpContext.Connection.RemoteIpAddress?.ToString(), ct));

    [AllowAnonymous]
    [HttpPost("forgot-password")]
    [EnableRateLimiting("password-recovery")]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request, CancellationToken ct) => Respond(await auth.ForgotPassword(request.Email, ct));

    [AllowAnonymous]
    [HttpPost("reset-password")]
    [EnableRateLimiting("password-recovery")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request, CancellationToken ct) => Respond(await auth.ResetPassword(request, ct));

    [Authorize]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken cancellationToken) =>
        Respond(await auth.ChangePassword(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), request, cancellationToken));

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout([FromBody] LogoutRequest request, CancellationToken ct) => Respond(await auth.Logout(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), request.RefreshToken, ct));
}
