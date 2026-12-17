using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.BAL;

namespace TuitionCenter.API.Controllers;

/// <summary>Admin fees: fee structures, invoices and payments. (Students use StudentFeesController.)</summary>
[Route("api/fees")]
[Authorize(Policy = "Admin")]
public sealed class FeeController(FeeBAL fees) : ApiControllerBase
{
    /// <summary>
    /// GET /api/fees/structures — handled by <see cref="FeeBAL.ListStructures"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet("structures")]
    public async Task<IActionResult> Structures(CancellationToken ct) => Respond(await fees.ListStructures(ct));

    /// <summary>
    /// POST /api/fees/structures — handled by <see cref="FeeBAL.CreateStructure"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPost("structures")]
    public async Task<IActionResult> CreateStructure([FromBody] FeeStructureRequest request, CancellationToken ct)
        => Respond(await fees.CreateStructure(request, ct));

    /// <summary>
    /// PUT /api/fees/structures/{id:int} — handled by <see cref="FeeBAL.UpdateStructure"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="id">The record id from the route.</param>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPut("structures/{id:int}")]
    public async Task<IActionResult> UpdateStructure(int id, [FromBody] FeeStructureRequest request, CancellationToken ct)
        => Respond(await fees.UpdateStructure(id, request, ct));

    /// <summary>
    /// DELETE /api/fees/structures/{id:int} — handled by <see cref="FeeBAL.DeactivateStructure"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="id">The record id from the route.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpDelete("structures/{id:int}")]
    public async Task<IActionResult> DeactivateStructure(int id, CancellationToken ct) => Respond(await fees.DeactivateStructure(id, ct));

    /// <summary>
    /// POST /api/fees/invoices/generate — handled by <see cref="FeeBAL.GenerateInvoices"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPost("invoices/generate")]
    public async Task<IActionResult> GenerateInvoices([FromBody] InvoiceGenerationRequest request, CancellationToken ct)
        => Respond(await fees.GenerateInvoices(request, ct));

    /// <summary>
    /// GET /api/fees/invoices — handled by <see cref="FeeBAL.ListInvoices"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="studentId">Optional student filter.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet("invoices")]
    public async Task<IActionResult> Invoices([FromQuery] int? studentId, CancellationToken ct)
        => Respond(await fees.ListInvoices(studentId, ct));

    /// <summary>
    /// GET /api/fees/payments — handled by <see cref="FeeBAL.PaymentHistory"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="studentId">Optional student filter.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet("payments")]
    public async Task<IActionResult> Payments([FromQuery] int? studentId, CancellationToken ct)
        => Respond(await fees.PaymentHistory(studentId, ct));

    /// <summary>
    /// POST /api/fees/payments — handled by <see cref="FeeBAL.RecordPayment"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpPost("payments")]
    public async Task<IActionResult> RecordPayment([FromBody] PaymentRequest request, CancellationToken ct)
        => Respond(await fees.RecordPayment(request, ct));
}
