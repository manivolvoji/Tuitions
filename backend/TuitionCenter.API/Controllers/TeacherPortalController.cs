using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionCenter.BAL.Common;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.BAL;

namespace TuitionCenter.API.Controllers;

/// <summary>The teacher portal: the signed-in teacher's classes, students, timetable and homework.</summary>
[Route("api/teacher")]
[Authorize(Policy = "Teacher")]
public sealed class TeacherPortalController(TeacherPortalBAL portal) : ApiControllerBase
{
    /// <summary>
    /// GET /api/teacher/students — handled by <see cref="TeacherPortalBAL.AllStudents"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="page">Page number, starting at 1 (optional).</param>
    /// <param name="pageSize">Rows per page (optional).</param>
    /// <param name="search">Optional text to search for.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet("students")]
    public async Task<IActionResult> AllStudents(
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        [FromQuery] string? search,
        CancellationToken ct)
        => Respond(await portal.AllStudents(UserId, page, pageSize, search, ct));

    /// <summary>
    /// GET /api/teacher/classes — handled by <see cref="TeacherPortalBAL.Classes"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet("classes")]
    public async Task<IActionResult> Classes(CancellationToken ct) => Respond(await portal.Classes(UserId, ct));

    /// <summary>
    /// GET /api/teacher/classes/{classId:int}/students — handled by <see cref="TeacherPortalBAL.Students"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="classId">The class id.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet("classes/{classId:int}/students")]
    public async Task<IActionResult> Students(int classId, CancellationToken ct) => Respond(await portal.Students(UserId, classId, ct));

    /// <summary>
    /// GET /api/teacher/attendance — handled by <see cref="TeacherPortalBAL.AttendanceRoster"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="classId">The class id.</param>
    /// <param name="date">The day (optional; defaults to today in the centre time zone).</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet("attendance")]
    public async Task<IActionResult> AttendanceRoster([FromQuery] int classId, [FromQuery] DateOnly? date, CancellationToken ct)
        => Respond(await portal.AttendanceRoster(UserId, classId, date ?? CentreClock.Today, ct));

    /// <summary>
    /// GET /api/teacher/timetable — handled by <see cref="TeacherPortalBAL.Timetable"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet("timetable")]
    public async Task<IActionResult> Timetable(CancellationToken ct) => Respond(await portal.Timetable(UserId, ct));

    /// <summary>
    /// GET /api/teacher/homework — handled by <see cref="TeacherPortalBAL.HomeworkList"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet("homework")]
    public async Task<IActionResult> Homework(CancellationToken ct) => Respond(await portal.HomeworkList(UserId, ct));

    /// <summary>
    /// POST /api/teacher/homework — handled by <see cref="TeacherPortalBAL.CreateHomework"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPost("homework")]
    public async Task<IActionResult> CreateHomework([FromBody] HomeworkRequest request, CancellationToken ct)
        => Respond(await portal.CreateHomework(UserId, request, ct));

    /// <summary>
    /// GET /api/teacher/homework/{id:int}/submissions — handled by <see cref="TeacherPortalBAL.Submissions"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="id">The record id from the route.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet("homework/{id:int}/submissions")]
    public async Task<IActionResult> Submissions(int id, CancellationToken ct) => Respond(await portal.Submissions(UserId, id, ct));

    /// <summary>
    /// PUT /api/teacher/submissions/{id:int}/evaluate — handled by <see cref="TeacherPortalBAL.Evaluate"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="id">The record id from the route.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPut("submissions/{id:int}/evaluate")]
    public async Task<IActionResult> Evaluate(int id, [FromBody] HomeworkEvaluationRequest request, CancellationToken ct)
        => Respond(await portal.Evaluate(UserId, id, request, ct));
}
