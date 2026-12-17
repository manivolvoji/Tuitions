using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.BAL;

namespace TuitionCenter.API.Controllers;

/// <summary>Sign in, token refresh, sign out and password changes. Rate limits are set up in Extensions/RateLimitingSetup.cs.</summary>
[Route("api/auth")]
public sealed class AuthController(AuthBAL auth) : ApiControllerBase
{
    private string? ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    /// <summary>
    /// POST /api/auth/login — handled by <see cref="AuthBAL.Login"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPost("login")]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken ct)
        => Respond(await auth.Login(request, ClientIp, ct));

    /// <summary>
    /// POST /api/auth/refresh-token — handled by <see cref="AuthBAL.Refresh"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [AllowAnonymous]
    [HttpPost("refresh-token")]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Refresh([FromBody] RefreshTokenRequest request, CancellationToken ct)
        => Respond(await auth.Refresh(request.RefreshToken, ClientIp, ct));

    /// <summary>
    /// POST /api/auth/forgot-password — handled by <see cref="AuthBAL.ForgotPassword"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [AllowAnonymous]
    [HttpPost("forgot-password")]
    [EnableRateLimiting("password-recovery")]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request, CancellationToken ct)
        => Respond(await auth.ForgotPassword(request.Email, ct));

    /// <summary>
    /// POST /api/auth/reset-password — handled by <see cref="AuthBAL.ResetPassword"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [AllowAnonymous]
    [HttpPost("reset-password")]
    [EnableRateLimiting("password-recovery")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request, CancellationToken ct)
        => Respond(await auth.ResetPassword(request, ct));

    /// <summary>
    /// POST /api/auth/change-password — handled by <see cref="AuthBAL.ChangePassword"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [Authorize]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken ct)
        => Respond(await auth.ChangePassword(UserId, request, ct));

    /// <summary>
    /// POST /api/auth/logout — handled by <see cref="AuthBAL.Logout"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout([FromBody] LogoutRequest request, CancellationToken ct)
        => Respond(await auth.Logout(UserId, request.RefreshToken, ct));
}
