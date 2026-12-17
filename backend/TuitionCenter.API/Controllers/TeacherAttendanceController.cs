using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.BAL;

namespace TuitionCenter.API.Controllers;

/// <summary>Teacher attendance: teachers check in and out; admins keep the register.</summary>
[Route("api/teacher-attendance")]
[Authorize]
public sealed class TeacherAttendanceController(TeacherAttendanceBAL attendance) : ApiControllerBase
{
    /// <summary>
    /// GET /api/teacher-attendance/today — handled by <see cref="TeacherAttendanceBAL.Today"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet("today")]
    [Authorize(Policy = "Teacher")]
    public async Task<IActionResult> Today(CancellationToken ct) => Respond(await attendance.Today(UserId, ct));

    /// <summary>
    /// POST /api/teacher-attendance/check-in — handled by <see cref="TeacherAttendanceBAL.CheckIn"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPost("check-in")]
    [Authorize(Policy = "Teacher")]
    public async Task<IActionResult> CheckIn(CancellationToken ct) => Respond(await attendance.CheckIn(UserId, ct));

    /// <summary>
    /// POST /api/teacher-attendance/check-out — handled by <see cref="TeacherAttendanceBAL.CheckOut"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPost("check-out")]
    [Authorize(Policy = "Teacher")]
    public async Task<IActionResult> CheckOut(CancellationToken ct) => Respond(await attendance.CheckOut(UserId, ct));

    /// <summary>
    /// GET /api/teacher-attendance/me — handled by <see cref="TeacherAttendanceBAL.Mine"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="month">The month as yyyy-MM (optional; defaults to this month).</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet("me")]
    [Authorize(Policy = "Teacher")]
    public async Task<IActionResult> Mine([FromQuery] string? month, CancellationToken ct)
        => Respond(await attendance.Mine(UserId, month, ct));

    /// <summary>
    /// GET /api/teacher-attendance — handled by <see cref="TeacherAttendanceBAL.Register"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="date">The day (optional; defaults to today in the centre time zone).</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Register([FromQuery] DateOnly? date, CancellationToken ct)
        => Respond(await attendance.Register(date, ct));

    /// <summary>
    /// POST /api/teacher-attendance/mark — handled by <see cref="TeacherAttendanceBAL.Mark"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPost("mark")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Mark([FromBody] TeacherAttendanceMarkRequest request, CancellationToken ct)
        => Respond(await attendance.Mark(UserId, request, ct));

    /// <summary>
    /// GET /api/teacher-attendance/summary — handled by <see cref="TeacherAttendanceBAL.MonthlySummary"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="month">The month as yyyy-MM (optional; defaults to this month).</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet("summary")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Summary([FromQuery] string? month, CancellationToken ct)
        => Respond(await attendance.MonthlySummary(month, ct));
}
