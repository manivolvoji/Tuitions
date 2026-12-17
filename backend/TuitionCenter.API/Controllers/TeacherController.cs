using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.BAL;

namespace TuitionCenter.API.Controllers;

/// <summary>Admin: teacher accounts and which classes/subjects they teach.</summary>
[Route("api/teachers")]
[Authorize(Policy = "Admin")]
public sealed class TeacherController(TeacherBAL teachers) : ApiControllerBase
{
    /// <summary>
    /// GET /api/teachers — handled by <see cref="TeacherBAL.List"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Respond(await teachers.List(ct));

    /// <summary>
    /// POST /api/teachers — handled by <see cref="TeacherBAL.Create"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] TeacherRequest request, CancellationToken ct)
        => Respond(await teachers.Create(request, ct));

    /// <summary>
    /// PUT /api/teachers/{id:int} — handled by <see cref="TeacherBAL.Update"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="id">The record id from the route.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] TeacherUpdateRequest request, CancellationToken ct)
        => Respond(await teachers.Update(id, request, ct));

    /// <summary>
    /// PATCH /api/teachers/{id:int}/active — handled by <see cref="TeacherBAL.SetActive"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="id">The record id from the route.</param>
    /// <param name="active">True to activate, false to deactivate.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPatch("{id:int}/active")]
    public async Task<IActionResult> SetActive(int id, [FromQuery] bool active, CancellationToken ct)
        => Respond(await teachers.SetActive(id, active, ct));

    /// <summary>
    /// GET /api/teachers/{id:int}/assignments — handled by <see cref="TeacherBAL.GetAssignments"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="id">The record id from the route.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet("{id:int}/assignments")]
    public async Task<IActionResult> GetAssignments(int id, CancellationToken ct) => Respond(await teachers.GetAssignments(id, ct));

    /// <summary>
    /// POST /api/teachers/{id:int}/assignments — handled by <see cref="TeacherBAL.AddAssignment"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="id">The record id from the route.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPost("{id:int}/assignments")]
    public async Task<IActionResult> AddAssignment(int id, [FromBody] TeacherAssignmentRequest request, CancellationToken ct)
        => Respond(await teachers.AddAssignment(id, request, ct));

    /// <summary>
    /// DELETE /api/teachers/{id:int}/assignments/{assignmentId:int} — handled by <see cref="TeacherBAL.RemoveAssignment"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="id">The record id from the route.</param>
    /// <param name="assignmentId">The assignment id.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpDelete("{id:int}/assignments/{assignmentId:int}")]
    public async Task<IActionResult> RemoveAssignment(int id, int assignmentId, CancellationToken ct)
        => Respond(await teachers.RemoveAssignment(id, assignmentId, ct));
}
