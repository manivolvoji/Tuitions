using System.Data;
using System.Data.Common;
using MySqlConnector;

namespace TuitionCenter.DAL.Common;

/// <summary>
/// Small helpers for building stored procedure parameters and reading result columns by name.
/// </summary>
public static class Db
{
    /// <summary>
    /// An input parameter. A C# null becomes SQL NULL. The name must match the procedure's
    /// parameter, for example <c>Db.In("p_StudentId", studentId)</c>.
    /// </summary>
    /// <param name="name">Procedure parameter name.</param>
    /// <param name="value">The value to send; null is sent as NULL.</param>
    /// <returns>The parameter, ready to pass to a <see cref="DbHelper"/> method.</returns>
    public static MySqlParameter In(string name, object? value)
        => new(name, value ?? DBNull.Value) { Direction = ParameterDirection.Input };

    /// <summary>An output parameter, for example the id of a newly inserted row.</summary>
    /// <param name="name">Procedure parameter name, for example p_NewId.</param>
    /// <param name="type">Its MySQL type.</param>
    /// <returns>The parameter; read <c>.Value</c> after the call.</returns>
    public static MySqlParameter Out(string name, MySqlDbType type) => new(name, type) { Direction = ParameterDirection.Output };

    /// <summary>
    /// Joins ids into a comma-separated list for procedures that filter with FIND_IN_SET
    /// (MySQL procedures cannot take arrays).
    /// </summary>
    /// <param name="ids">The ids to join.</param>
    /// <returns>The ids joined with commas, for FIND_IN_SET.</returns>
    public static string IdList<T>(IEnumerable<T> ids) => string.Join(',', ids);

    /// <summary>True when the exception is MySQL's "duplicate entry for a unique key" error.</summary>
    /// <param name="ex">The exception to inspect.</param>
    /// <returns>True when the condition described above holds; otherwise false.</returns>
    public static bool IsDuplicateKey(Exception ex) => ex is MySqlException { ErrorCode: MySqlErrorCode.DuplicateKeyEntry };
}

/// <summary>
/// Reads columns by name from a <see cref="DbDataReader"/> row and converts them to C# types.
/// Column names are the aliases used in the procedures' SELECT lists.
/// </summary>
public static class DataReaderExtensions
{
    /// <summary>Reads an INT column.</summary>
    /// <param name="r">The data reader positioned on a row.</param>
    /// <param name="column">The column name.</param>
    /// <returns>The column value.</returns>
    public static int Int(this DbDataReader r, string column) => Convert.ToInt32(r[column]);
    /// <summary>Reads a nullable INT column (NULL → null).</summary>
    /// <param name="r">The data reader positioned on a row.</param>
    /// <param name="column">The column name.</param>
    /// <returns>The column value, or null when it is NULL.</returns>
    public static int? NullableInt(this DbDataReader r, string column) => r[column] is DBNull ? null : Convert.ToInt32(r[column]);
    /// <summary>Reads a BIGINT column.</summary>
    /// <param name="r">The data reader positioned on a row.</param>
    /// <param name="column">The column name.</param>
    /// <returns>The column value.</returns>
    public static long Long(this DbDataReader r, string column) => Convert.ToInt64(r[column]);
    /// <summary>Reads a text column that is never NULL.</summary>
    /// <param name="r">The data reader positioned on a row.</param>
    /// <param name="column">The column name.</param>
    /// <returns>The column value.</returns>
    public static string Str(this DbDataReader r, string column) => Convert.ToString(r[column])!;
    /// <summary>Reads a nullable text column (NULL → null).</summary>
    /// <param name="r">The data reader positioned on a row.</param>
    /// <param name="column">The column name.</param>
    /// <returns>The column value, or null when it is NULL.</returns>
    public static string? NullableStr(this DbDataReader r, string column) => r[column] is DBNull ? null : Convert.ToString(r[column]);
    /// <summary>Reads a DECIMAL column.</summary>
    /// <param name="r">The data reader positioned on a row.</param>
    /// <param name="column">The column name.</param>
    /// <returns>The total amount; 0 when there are no rows.</returns>
    public static decimal Dec(this DbDataReader r, string column) => Convert.ToDecimal(r[column]);
    /// <summary>Reads a nullable DECIMAL column (NULL → null).</summary>
    /// <param name="r">The data reader positioned on a row.</param>
    /// <param name="column">The column name.</param>
    /// <returns>The column value, or null when it is NULL.</returns>
    public static decimal? NullableDec(this DbDataReader r, string column) => r[column] is DBNull ? null : Convert.ToDecimal(r[column]);
    /// <summary>Reads a TINYINT(1) column as a bool.</summary>
    /// <param name="r">The data reader positioned on a row.</param>
    /// <param name="column">The column name.</param>
    /// <returns>True when the condition described above holds; otherwise false.</returns>
    public static bool Bool(this DbDataReader r, string column) => Convert.ToBoolean(r[column]);
    /// <summary>Reads a DATETIME column.</summary>
    /// <param name="r">The data reader positioned on a row.</param>
    /// <param name="column">The column name.</param>
    /// <returns>The column value.</returns>
    public static DateTime DateTime(this DbDataReader r, string column) => (DateTime)r[column];
    /// <summary>Reads a nullable DATETIME column (NULL → null).</summary>
    /// <param name="r">The data reader positioned on a row.</param>
    /// <param name="column">The column name.</param>
    /// <returns>The column value, or null when it is NULL.</returns>
    public static DateTime? NullableDateTime(this DbDataReader r, string column) => r[column] is DBNull ? null : (DateTime)r[column];
    /// <summary>Reads a DATE column as a DateOnly.</summary>
    /// <param name="r">The data reader positioned on a row.</param>
    /// <param name="column">The column name.</param>
    /// <returns>The column value.</returns>
    public static DateOnly Date(this DbDataReader r, string column) => DateOnly.FromDateTime((DateTime)r[column]);
    /// <summary>Reads a nullable DATE column as a DateOnly (NULL → null).</summary>
    /// <param name="r">The data reader positioned on a row.</param>
    /// <param name="column">The column name.</param>
    /// <returns>The column value, or null when it is NULL.</returns>
    public static DateOnly? NullableDate(this DbDataReader r, string column)
        => r[column] is DBNull ? null : DateOnly.FromDateTime((DateTime)r[column]);
    /// <summary>Reads a TIME column as a TimeOnly.</summary>
    /// <param name="r">The data reader positioned on a row.</param>
    /// <param name="column">The column name.</param>
    /// <returns>The column value.</returns>
    public static TimeOnly Time(this DbDataReader r, string column) => TimeOnly.FromTimeSpan((TimeSpan)r[column]);
    /// <summary>Reads a GUID column stored as binary or text.</summary>
    /// <param name="r">The data reader positioned on a row.</param>
    /// <param name="column">The column name.</param>
    /// <returns>The column value.</returns>
    public static Guid Guid(this DbDataReader r, string column)
        => r[column] is Guid g ? g : System.Guid.Parse(Convert.ToString(r[column])!);
}
