using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.BAL;

namespace TuitionCenter.API.Controllers;

/// <summary>Classes and the subjects taught in each. The list is public (used by the enquiry form).</summary>
[Route("api/classes")]
public sealed class ClassController(ClassBAL classes) : ApiControllerBase
{
    /// <summary>
    /// GET /api/classes — handled by <see cref="ClassBAL.List"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> List(CancellationToken ct) => Respond(await classes.List(ct));

    /// <summary>
    /// GET /api/classes/{classId:int}/subjects — handled by <see cref="ClassBAL.ListSubjects"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="classId">The class id.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet("{classId:int}/subjects")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Subjects(int classId, CancellationToken ct) => Respond(await classes.ListSubjects(classId, ct));

    /// <summary>
    /// POST /api/classes/{classId:int}/subjects — handled by <see cref="ClassBAL.AddSubject"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="classId">The class id.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPost("{classId:int}/subjects")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> AddSubject(int classId, [FromBody] SubjectRequest request, CancellationToken ct)
        => Respond(await classes.AddSubject(classId, request, ct));

    /// <summary>
    /// POST /api/classes — handled by <see cref="ClassBAL.Create"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPost]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Create([FromBody] ClassRequest request, CancellationToken ct)
        => Respond(await classes.Create(request, ct));

    /// <summary>
    /// PUT /api/classes/{id:int} — handled by <see cref="ClassBAL.Update"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="id">The record id from the route.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPut("{id:int}")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Update(int id, [FromBody] ClassRequest request, CancellationToken ct)
        => Respond(await classes.Update(id, request, ct));

    /// <summary>
    /// DELETE /api/classes/{id:int} — handled by <see cref="ClassBAL.Deactivate"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="id">The record id from the route.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpDelete("{id:int}")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Deactivate(int id, CancellationToken ct) => Respond(await classes.Deactivate(id, ct));
}
