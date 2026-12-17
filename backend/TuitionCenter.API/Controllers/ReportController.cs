using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionCenter.BAL.Common;
using TuitionCenter.BAL;

namespace TuitionCenter.API.Controllers;

/// <summary>Admin reports: a summary and CSV downloads (UTF-8 with BOM so Excel opens them correctly).</summary>
[Route("api/reports")]
[Authorize(Policy = "Admin")]
public sealed class ReportController(ReportBAL reports) : ApiControllerBase
{
    /// <summary>
    /// GET /api/reports/summary — handled by <see cref="ReportBAL.Summary"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The standard envelope { statusCode, message, data } with the BAL result's HTTP status.</returns>
    [HttpGet("summary")]
    public async Task<IActionResult> Summary(CancellationToken ct) => Respond(await reports.Summary(ct));

    /// <summary>
    /// GET /api/reports/students.csv — handled by <see cref="ReportBAL.StudentRoster"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The file, or the standard error envelope.</returns>
    [HttpGet("students.csv")]
    public async Task<IActionResult> Students(CancellationToken ct) => Csv(await reports.StudentRoster(ct));

    /// <summary>
    /// GET /api/reports/payments.csv — handled by <see cref="ReportBAL.FeePayments"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The file, or the standard error envelope.</returns>
    [HttpGet("payments.csv")]
    public async Task<IActionResult> Payments(CancellationToken ct) => Csv(await reports.FeePayments(ct));

    /// <summary>
    /// GET /api/reports/teachers.csv — handled by <see cref="ReportBAL.TeacherRoster"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The file, or the standard error envelope.</returns>
    [HttpGet("teachers.csv")]
    public async Task<IActionResult> Teachers(CancellationToken ct) => Csv(await reports.TeacherRoster(ct));

    /// <summary>
    /// GET /api/reports/attendance.csv — handled by <see cref="ReportBAL.AttendanceReport"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The file, or the standard error envelope.</returns>
    [HttpGet("attendance.csv")]
    public async Task<IActionResult> Attendance(CancellationToken ct) => Csv(await reports.AttendanceReport(ct));

    /// <summary>
    /// GET /api/reports/examinations.csv — handled by <see cref="ReportBAL.ExaminationReport"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The file, or the standard error envelope.</returns>
    [HttpGet("examinations.csv")]
    public async Task<IActionResult> Examinations(CancellationToken ct) => Csv(await reports.ExaminationReport(ct));

    /// <summary>
    /// GET /api/reports/class-performance.csv — handled by <see cref="ReportBAL.ClassPerformanceReport"/>.
    /// Validation and business rules live in the BAL; this action only passes the caller and input through.
    /// </summary>
    /// <param name="ct">Cancelled when the client disconnects.</param>
    /// <returns>The file, or the standard error envelope.</returns>
    [HttpGet("class-performance.csv")]
    public async Task<IActionResult> ClassPerformance(CancellationToken ct) => Csv(await reports.ClassPerformanceReport(ct));

    private IActionResult Csv(CsvReport report) =>
        File(
            Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(report.Content)).ToArray(),
            "text/csv; charset=utf-8",
            report.FileName);
}
