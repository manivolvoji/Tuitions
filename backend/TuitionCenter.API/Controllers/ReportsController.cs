using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TuitionManagement.API.BAL;

namespace TuitionManagement.API.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize(Policy = "Admin")]
public sealed class ReportsController(ReportService reports) : ControllerBase
{
    [HttpGet("summary")]
    public async Task<IActionResult> Summary(CancellationToken ct) => Ok(new { success = true, message = "Report summary loaded", data = await reports.Summary(ct), errors = Array.Empty<string>() });

    [HttpGet("students.csv")]
    public async Task<IActionResult> Students(CancellationToken ct) => Csv(await reports.StudentRoster(ct));

    [HttpGet("payments.csv")]
    public async Task<IActionResult> Payments(CancellationToken ct) => Csv(await reports.FeePayments(ct));

    [HttpGet("teachers.csv")]
    public async Task<IActionResult> Teachers(CancellationToken ct) => Csv(await reports.TeacherRoster(ct));

    [HttpGet("attendance.csv")]
    public async Task<IActionResult> Attendance(CancellationToken ct) => Csv(await reports.AttendanceReport(ct));

    [HttpGet("examinations.csv")]
    public async Task<IActionResult> Examinations(CancellationToken ct) => Csv(await reports.ExaminationReport(ct));

    [HttpGet("class-performance.csv")]
    public async Task<IActionResult> ClassPerformance(CancellationToken ct) => Csv(await reports.ClassPerformanceReport(ct));

    private IActionResult Csv(CsvReport report) => File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(report.Content)).ToArray(), "text/csv; charset=utf-8", report.FileName);
}
