using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionCenter.BAL.Common;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.BAL;

namespace TuitionCenter.API.Controllers;

/// <summary>The student portal: everything a signed-in student sees about themselves.</summary>
[Route("api/student")]
[Authorize(Policy = "Student")]
public sealed class StudentPortalController(StudentPortalBAL portal) : ApiControllerBase
{
    /// <summary>
    /// GET /api/student/profile — handled by <see cref="StudentPortalBAL.Profile"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet("profile")]
    public async Task<IActionResult> Profile(CancellationToken ct) => Respond(await portal.Profile(UserId, ct));

    /// <summary>
    /// PUT /api/student/profile — handled by <see cref="StudentPortalBAL.UpdateProfile"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPut("profile")]
    public async Task<IActionResult> UpdateProfile([FromBody] StudentProfileUpdateRequest request, CancellationToken ct)
        => Respond(await portal.UpdateProfile(UserId, request, ct));

    /// <summary>
    /// GET /api/student/subjects — handled by <see cref="StudentPortalBAL.Subjects"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet("subjects")]
    public async Task<IActionResult> Subjects(CancellationToken ct) => Respond(await portal.Subjects(UserId, ct));

    /// <summary>
    /// GET /api/student/timetable — handled by <see cref="StudentPortalBAL.Timetable"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet("timetable")]
    public async Task<IActionResult> Timetable(CancellationToken ct) => Respond(await portal.Timetable(UserId, ct));

    /// <summary>
    /// GET /api/student/homework — handled by <see cref="StudentPortalBAL.HomeworkList"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet("homework")]
    public async Task<IActionResult> Homework(CancellationToken ct) => Respond(await portal.HomeworkList(UserId, ct));

    /// <summary>
    /// POST /api/student/homework/{id:int}/submit — handled by <see cref="StudentPortalBAL.SubmitHomework"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="id">The record id from the route.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPost("homework/{id:int}/submit")]
    public async Task<IActionResult> SubmitHomework(int id, [FromBody] HomeworkSubmissionRequest request, CancellationToken ct)
        => Respond(await portal.SubmitHomework(UserId, id, request, ct));

    /// <summary>
    /// POST /api/student/homework/{id:int}/attachment — uploads a file and submits it as the answer; handled by
    /// <see cref="StudentPortalBAL.SubmitHomeworkAttachment"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="id">The homework id from the route.</param>
    /// <param name="file">The answer file (multipart form field "file").</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPost("homework/{id:int}/attachment")]
    [RequestSizeLimit(UploadBAL.MaxFileSize)]
    public async Task<IActionResult> UploadHomeworkAttachment(int id, IFormFile file, CancellationToken ct) =>
        Respond(await portal.SubmitHomeworkAttachment(UserId, id, ToUploadRequest(file), BaseUrl, ct));

    /// <summary>
    /// GET /api/student/results — handled by <see cref="StudentPortalBAL.Results"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet("results")]
    public async Task<IActionResult> Results(CancellationToken ct) => Respond(await portal.Results(UserId, ct));

    /// <summary>
    /// GET /api/student/fees — handled by <see cref="StudentPortalBAL.Fees"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet("fees")]
    public async Task<IActionResult> Fees(CancellationToken ct) => Respond(await portal.Fees(UserId, ct));
}
