using System.Reflection;
using System.Text.RegularExpressions;
using MySqlConnector;

namespace TuitionCenter.DAL.Common;

/// <summary>
/// Installs the stored procedures in TuitionCenter.DAL/StoredProcedures/*.sql into the database.
/// Runs at startup, after the EF migrations have created the tables.
///
/// The .sql files are embedded in the DAL assembly. Each file uses the MySQL client format,
/// so it also runs as-is in the mysql command line or MySQL Workbench:
/// <code>
/// DELIMITER $$
/// DROP PROCEDURE IF EXISTS USP_Tuition_Example $$
/// CREATE PROCEDURE USP_Tuition_Example(IN p_Id INT)
/// BEGIN
///     SELECT ...;
/// END $$
/// DELIMITER ;
/// </code>
/// The deployer drops the DELIMITER lines and runs each $$-terminated statement on its own.
/// </summary>
public static class StoredProcedureDeployer
{
    /// <summary>
    /// Drops and re-creates every stored procedure, so the database always matches the .sql files.
    /// </summary>
    /// <param name="connectionString">The MySQL connection string. The user needs CREATE ROUTINE and ALTER ROUTINE.</param>
    /// <returns>The number of procedures created.</returns>
    public static async Task<int> DeployAsync(string connectionString)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        var created = 0;
        foreach (var (file, statement) in ReadStatements())
        {
            await using var command = new MySqlCommand(statement, connection);
            try
            {
                await command.ExecuteNonQueryAsync();
            }
            catch (MySqlException ex)
            {
                throw new InvalidOperationException($"Stored procedure script {file} failed: {ex.Message}\n{statement}", ex);
            }
            if (statement.StartsWith("CREATE PROCEDURE", StringComparison.OrdinalIgnoreCase)) created++;
        }
        return created;
    }

    /// <summary>Every statement in every embedded .sql file, in file-name order.</summary>
    private static IEnumerable<(string File, string Statement)> ReadStatements()
    {
        var assembly = Assembly.GetExecutingAssembly();
        foreach (var resource in assembly.GetManifestResourceNames().Where(n => n.EndsWith(
            ".sql",
            StringComparison.OrdinalIgnoreCase)).Order())
        {
            using var stream = assembly.GetManifestResourceStream(resource)!;
            using var reader = new StreamReader(stream);
            var script = Regex.Replace(
                reader.ReadToEnd(),
                @"^\s*DELIMITER\s+\S+\s*$",
                "",
                RegexOptions.Multiline | RegexOptions.IgnoreCase);
            foreach (var part in script.Split("$$"))
            {
                // Strip comment-only lines at the start so "-- comment\nCREATE ..." is detected as a CREATE.
                var statement = Regex.Replace(part, @"^(\s*--[^\n]*\n)+", "").Trim();
                if (statement.Length > 0) yield return (resource, statement);
            }
        }
    }
}
