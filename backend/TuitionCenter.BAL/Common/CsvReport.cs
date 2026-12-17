using System.Globalization;

namespace TuitionCenter.BAL.Common;

/// <summary>A CSV file built by ReportService; the controller sends it as a download.</summary>
public sealed record CsvReport(string FileName, string Content)
{
    /// <summary>Builds a CSV from a header line and rows of cell values. Every cell is quoted.</summary>
    /// <param name="fileName">The stored file name.</param>
    /// <param name="header">The CSV header line.</param>
    /// <param name="rows">The CSV rows, one array of cells per row.</param>
    /// <returns>The CSV file name and content.</returns>
    public static CsvReport Build(string fileName, string header, IEnumerable<IEnumerable<string>> rows)
    {
        var lines = new List<string> { header };
        lines.AddRange(rows.Select(cells => string.Join(',', cells.Select(Quote))));
        return new CsvReport(fileName, string.Join("\r\n", lines));
    }

    /// <summary>Formats a number with a dot as decimal separator, whatever the server culture.</summary>
    /// <param name="value">The value.</param>
    /// <param name="format">A .NET number format.</param>
    /// <returns>The formatted number.</returns>
    public static string Number(decimal value, string format) => value.ToString(format, CultureInfo.InvariantCulture);

    private static string Quote(string value) => $"\"{value.Replace("\"", "\"\"")}\"";
}
