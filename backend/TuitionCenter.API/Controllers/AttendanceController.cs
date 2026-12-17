using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.BAL;

namespace TuitionCenter.API.Controllers;

/// <summary>Student attendance: class registers for staff, and a student's own record.</summary>
[Route("api/attendance")]
[Authorize]
public sealed class AttendanceController(AttendanceBAL attendance) : ApiControllerBase
{
    /// <summary>
    /// GET /api/attendance/me — handled by <see cref="AttendanceBAL.ForStudent"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="month">The month as yyyy-MM (optional; defaults to this month).</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet("me")]
    [Authorize(Policy = "Student")]
    public async Task<IActionResult> Mine([FromQuery] string? month, CancellationToken ct)
        => Respond(await attendance.ForStudent(UserId, month, ct));

    /// <summary>
    /// POST /api/attendance/mark — handled by <see cref="AttendanceBAL.Mark"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPost("mark")]
    [Authorize(Policy = "AdminOrTeacher")]
    public async Task<IActionResult> Mark([FromBody] AttendanceRequest request, CancellationToken ct)
        => Respond(await attendance.Mark(UserId, Role, request, ct));

    /// <summary>
    /// GET /api/attendance/classes — handled by <see cref="AttendanceBAL.Classes"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet("classes")]
    [Authorize(Policy = "AdminOrTeacher")]
    public async Task<IActionResult> Classes(CancellationToken ct) => Respond(await attendance.Classes(UserId, Role, ct));

    /// <summary>
    /// GET /api/attendance/register — handled by <see cref="AttendanceBAL.Register"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="classId">The class id.</param>
    /// <param name="date">The day (optional; defaults to today in the centre time zone).</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet("register")]
    [Authorize(Policy = "AdminOrTeacher")]
    public async Task<IActionResult> Register([FromQuery] int classId, [FromQuery] DateOnly? date, CancellationToken ct)
        => Respond(await attendance.Register(UserId, Role, classId, date, ct));

    /// <summary>
    /// POST /api/attendance/register — handled by <see cref="AttendanceBAL.SaveRegister"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPost("register")]
    [Authorize(Policy = "AdminOrTeacher")]
    public async Task<IActionResult> SaveRegister([FromBody] AttendanceRegisterRequest request, CancellationToken ct)
        => Respond(await attendance.SaveRegister(UserId, Role, request, ct));

    /// <summary>
    /// GET /api/attendance/summary — handled by <see cref="AttendanceBAL.MonthlySummary"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="classId">The class id.</param>
    /// <param name="month">The month as yyyy-MM (optional; defaults to this month).</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet("summary")]
    [Authorize(Policy = "AdminOrTeacher")]
    public async Task<IActionResult> Summary([FromQuery] int classId, [FromQuery] string? month, CancellationToken ct)
        => Respond(await attendance.MonthlySummary(UserId, Role, classId, month, ct));
}
