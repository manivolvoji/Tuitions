using System.Data;
using System.Data.Common;
using MySqlConnector;

namespace TuitionCenter.DAL.Common;

/// <summary>
/// Runs MySQL stored procedures with plain ADO.NET (MySqlConnection, MySqlCommand,
/// MySqlDataReader, MySqlParameter, MySqlDataAdapter). Every DAL class uses this helper, so
/// opening connections, attaching parameters and transactions is written once.
///
/// Every method opens its own connection and closes it when it is done; MySqlConnector pools
/// connections, so this is cheap. Use <see cref="InTransactionAsync"/> when several procedures
/// must succeed or fail together.
/// </summary>
public sealed class DbHelper(string connectionString)
{
    /// <summary>
    /// Executes a procedure that returns rows and maps every row with <paramref name="map"/>.
    /// </summary>
    /// <param name="procedure">Stored procedure name, for example USP_Tuition_ListSubjects.</param>
    /// <param name="map">Turns the current reader row into a response model.</param>
    /// <param name="ct">Cancels the database call.</param>
    /// <param name="parameters">Procedure parameters; build them with <see cref="Db.In"/> and <see cref="Db.Out"/>.</param>
    /// <returns>One mapped item per row, in the order the procedure returns them.</returns>
    public async Task<List<T>> QueryAsync<T>(
        string procedure,
        Func<DbDataReader, T> map,
        CancellationToken ct,
        params MySqlParameter[] parameters)
    {
        await using var connection = await OpenAsync(ct);
        return await Runner.QueryAsync(connection, null, procedure, map, ct, parameters);
    }

    /// <summary>Executes a procedure and maps its first row, or returns null when it returns no rows.</summary>
    /// <param name="procedure">The stored procedure name.</param>
    /// <param name="map">Turns the current row into a result object.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <param name="parameters">The procedure parameters (see Db.In / Db.Out).</param>
    /// <returns>The first mapped row, or null.</returns>
    public async Task<T?> QuerySingleAsync<T>(
        string procedure,
        Func<DbDataReader, T> map,
        CancellationToken ct,
        params MySqlParameter[] parameters) where T : class
    {
        var rows = await QueryAsync(procedure, map, ct, parameters);
        return rows.FirstOrDefault();
    }

    /// <summary>
    /// Executes a paged procedure. The procedure must return two result sets: first one row with
    /// the total number of matching rows, then the rows of the requested page.
    /// </summary>
    /// <param name="procedure">The stored procedure name.</param>
    /// <param name="map">Turns the current row into a result object.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <param name="parameters">The procedure parameters (see Db.In / Db.Out).</param>
    /// <returns>The total count and the mapped rows of the page.</returns>
    public async Task<(int Total, List<T> Items)> QueryPageAsync<T>(
        string procedure,
        Func<DbDataReader, T> map,
        CancellationToken ct,
        params MySqlParameter[] parameters)
    {
        await using var connection = await OpenAsync(ct);
        await using var command = Runner.Create(connection, null, procedure, parameters);
        await using var reader = await command.ExecuteReaderAsync(ct);

        var total = 0;
        if (await reader.ReadAsync(ct)) total = Convert.ToInt32(reader.GetValue(0));
        await reader.NextResultAsync(ct);

        var items = new List<T>();
        while (await reader.ReadAsync(ct)) items.Add(map(reader));
        return (total, items);
    }

    /// <summary>Executes a procedure that returns one value (a count, a sum or an id).</summary>
    /// <param name="procedure">The stored procedure name.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <param name="parameters">The procedure parameters (see Db.In / Db.Out).</param>
    /// <returns>The first column of the first row, or null when there is no row or the value is NULL.</returns>
    public async Task<object?> ScalarAsync(string procedure, CancellationToken ct, params MySqlParameter[] parameters)
    {
        await using var connection = await OpenAsync(ct);
        return await Runner.ScalarAsync(connection, null, procedure, ct, parameters);
    }

    /// <summary>Executes an insert, update or delete procedure.</summary>
    /// <param name="procedure">The stored procedure name.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <param name="parameters">The procedure parameters (see Db.In / Db.Out).</param>
    /// <returns>The number of rows the procedure changed.</returns>
    public async Task<int> ExecuteAsync(string procedure, CancellationToken ct, params MySqlParameter[] parameters)
    {
        await using var connection = await OpenAsync(ct);
        return await Runner.ExecuteAsync(connection, null, procedure, ct, parameters);
    }

    /// <summary>
    /// Executes a procedure and fills a <see cref="DataTable"/> with MySqlDataAdapter. Useful for
    /// reports and exports where the columns are used as they come from the database.
    /// </summary>
    /// <param name="procedure">The stored procedure name.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <param name="parameters">The procedure parameters (see Db.In / Db.Out).</param>
    /// <returns>All rows of the first result set.</returns>
    public async Task<DataTable> GetDataTableAsync(string procedure, CancellationToken ct, params MySqlParameter[] parameters)
    {
        await using var connection = await OpenAsync(ct);
        await using var command = Runner.Create(connection, null, procedure, parameters);
        using var adapter = new MySqlDataAdapter(command);
        var table = new DataTable();
        adapter.Fill(table);
        return table;
    }

    /// <summary>
    /// Runs several procedure calls in one database transaction. If <paramref name="work"/> throws,
    /// or returns false, everything is rolled back; otherwise it is committed.
    /// </summary>
    /// <param name="work">The calls to make, through the <see cref="DbTransactionContext"/> it receives.</param>
    /// <param name="ct">Cancels the database calls.</param>
    /// <returns>True when the transaction was committed.</returns>
    public async Task<bool> InTransactionAsync(Func<DbTransactionContext, Task<bool>> work, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        try
        {
            if (!await work(new DbTransactionContext(connection, transaction)))
            {
                await transaction.RollbackAsync(ct);
                return false;
            }
            await transaction.CommitAsync(ct);
            return true;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private async Task<MySqlConnection> OpenAsync(CancellationToken ct)
    {
        var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync(ct);
        return connection;
    }
}

/// <summary>
/// The connection and transaction handed to <see cref="DbHelper.InTransactionAsync"/>. Every call
/// made through it joins the same transaction.
/// </summary>
public sealed class DbTransactionContext(MySqlConnection connection, MySqlTransaction transaction)
{
    /// <summary>Executes a procedure inside the transaction and maps every row.</summary>
    /// <param name="procedure">The stored procedure name.</param>
    /// <param name="map">Turns the current row into a result object.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <param name="parameters">The procedure parameters (see Db.In / Db.Out).</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<T>> QueryAsync<T>(
        string procedure,
        Func<DbDataReader, T> map,
        CancellationToken ct,
        params MySqlParameter[] parameters)
        =>
            Runner.QueryAsync(connection, transaction, procedure, map, ct, parameters);

    /// <summary>Executes a procedure inside the transaction and returns the first value.</summary>
    /// <param name="procedure">The stored procedure name.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <param name="parameters">The procedure parameters (see Db.In / Db.Out).</param>
    /// <returns>The first column of the first row, or null when there is no row or it is NULL.</returns>
    public Task<object?> ScalarAsync(string procedure, CancellationToken ct, params MySqlParameter[] parameters) =>
        Runner.ScalarAsync(connection, transaction, procedure, ct, parameters);

    /// <summary>Executes an insert, update or delete procedure inside the transaction.</summary>
    /// <param name="procedure">The stored procedure name.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <param name="parameters">The procedure parameters (see Db.In / Db.Out).</param>
    /// <returns>The number of rows changed.</returns>
    public Task<int> ExecuteAsync(string procedure, CancellationToken ct, params MySqlParameter[] parameters) =>
        Runner.ExecuteAsync(connection, transaction, procedure, ct, parameters);
}

/// <summary>The shared command code used by <see cref="DbHelper"/> and <see cref="DbTransactionContext"/>.</summary>
internal static class Runner
{
    /// <summary>Builds a stored-procedure command on the connection (and transaction, if any) with the parameters attached.</summary>
    /// <param name="connection">An open connection.</param>
    /// <param name="transaction">The transaction to join, or null.</param>
    /// <param name="procedure">The stored procedure name.</param>
    /// <param name="parameters">The procedure parameters (see Db.In / Db.Out).</param>
    /// <returns>The command, ready to execute.</returns>
    public static MySqlCommand Create(
        MySqlConnection connection,
        MySqlTransaction? transaction,
        string procedure,
        MySqlParameter[] parameters)
    {
        var command = new MySqlCommand(procedure, connection, transaction) { CommandType = CommandType.StoredProcedure };
        command.Parameters.AddRange(parameters);
        return command;
    }

    /// <summary>Executes a procedure and maps every row of its first result set.</summary>
    /// <param name="connection">An open connection.</param>
    /// <param name="transaction">The transaction to join, or null.</param>
    /// <param name="procedure">The stored procedure name.</param>
    /// <param name="map">Turns the current row into a result object.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <param name="parameters">The procedure parameters (see Db.In / Db.Out).</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public static async Task<List<T>> QueryAsync<T>(
        MySqlConnection connection,
        MySqlTransaction? transaction,
        string procedure,
        Func<DbDataReader, T> map,
        CancellationToken ct,
        MySqlParameter[] parameters)
    {
        await using var command = Create(connection, transaction, procedure, parameters);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var rows = new List<T>();
        while (await reader.ReadAsync(ct)) rows.Add(map(reader));
        return rows;
    }

    /// <summary>Executes a procedure and returns the first column of the first row.</summary>
    /// <param name="connection">An open connection.</param>
    /// <param name="transaction">The transaction to join, or null.</param>
    /// <param name="procedure">The stored procedure name.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <param name="parameters">The procedure parameters (see Db.In / Db.Out).</param>
    /// <returns>The first column of the first row, or null when there is no row or it is NULL.</returns>
    public static async Task<object?> ScalarAsync(
        MySqlConnection connection,
        MySqlTransaction? transaction,
        string procedure,
        CancellationToken ct,
        MySqlParameter[] parameters)
    {
        await using var command = Create(connection, transaction, procedure, parameters);
        var value = await command.ExecuteScalarAsync(ct);
        return value is DBNull ? null : value;
    }

    /// <summary>Executes a procedure that changes data.</summary>
    /// <param name="connection">An open connection.</param>
    /// <param name="transaction">The transaction to join, or null.</param>
    /// <param name="procedure">The stored procedure name.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <param name="parameters">The procedure parameters (see Db.In / Db.Out).</param>
    /// <returns>The number of rows changed.</returns>
    public static async Task<int> ExecuteAsync(
        MySqlConnection connection,
        MySqlTransaction? transaction,
        string procedure,
        CancellationToken ct,
        MySqlParameter[] parameters)
    {
        await using var command = Create(connection, transaction, procedure, parameters);
        return await command.ExecuteNonQueryAsync(ct);
    }
}
