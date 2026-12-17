using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.BAL;

namespace TuitionCenter.API.Controllers;

/// <summary>Exams: admins create them, add subject papers and publish results.</summary>
[Route("api/exams")]
[Authorize]
public sealed class ExamController(ExamBAL exams) : ApiControllerBase
{
    /// <summary>
    /// GET /api/exams — handled by <see cref="ExamBAL.List"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Respond(await exams.List(UserId, Role, ct));

    /// <summary>
    /// POST /api/exams — handled by <see cref="ExamBAL.Create"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPost]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Create([FromBody] ExamRequest request, CancellationToken ct)
        => Respond(await exams.Create(UserId, request, ct));

    /// <summary>
    /// POST /api/exams/{id:int}/subjects — handled by <see cref="ExamBAL.AddSubject"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="id">The record id from the route.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPost("{id:int}/subjects")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> AddSubject(int id, [FromBody] ExamSubjectRequest request, CancellationToken ct)
        => Respond(await exams.AddSubject(id, request, ct));

    /// <summary>
    /// PUT /api/exams/{id:int}/publish — handled by <see cref="ExamBAL.Publish"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="id">The record id from the route.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPut("{id:int}/publish")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Publish(int id, CancellationToken ct) => Respond(await exams.Publish(id, ct));
}
