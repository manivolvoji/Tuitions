using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionManagement.API.BAL;
using TuitionManagement.API.Contracts;

namespace TuitionManagement.API.Controllers;

[ApiController]
[Route("api/fees")]
[Authorize(Policy = "Admin")]
public sealed class FeeManagementController(FeeManagementService fees, CoreWorkflowService workflows) : ApiControllerBase
{
    [HttpGet("structures")]
    public async Task<IActionResult> Structures(CancellationToken ct) => Respond(await fees.ListStructures(ct));

    [HttpPost("structures")]
    public async Task<IActionResult> CreateStructure([FromBody] FeeStructureRequest request, CancellationToken ct) => Respond(await fees.CreateStructure(request, ct));

    [HttpPut("structures/{id:int}")]
    public async Task<IActionResult> UpdateStructure(int id, [FromBody] FeeStructureRequest request, CancellationToken ct) => Respond(await fees.UpdateStructure(id, request, ct));

    [HttpDelete("structures/{id:int}")]
    public async Task<IActionResult> DeactivateStructure(int id, CancellationToken ct) => Respond(await fees.DeactivateStructure(id, ct));

    [HttpPost("invoices/generate")]
    public async Task<IActionResult> GenerateInvoices([FromBody] InvoiceGenerationRequest request, CancellationToken ct) => Respond(await fees.GenerateInvoices(request, ct));

    [HttpGet("payments")]
    public async Task<IActionResult> Payments([FromQuery] int? studentId, CancellationToken ct) => Respond(await fees.PaymentHistory(studentId, ct));

    [HttpGet("invoices")]
    public async Task<IActionResult> Invoices([FromQuery] int? studentId, CancellationToken ct) => Respond(await fees.ListInvoices(studentId, ct));

    [HttpPost("payments")]
    public async Task<IActionResult> RecordPayment([FromBody] PaymentInput request, CancellationToken ct) => Respond(await workflows.RecordPayment(request, ct));
}
