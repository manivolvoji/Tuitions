using MySqlConnector;
using TuitionCenter.DAL.Common;
using TuitionCenter.DAL.Entities;
using TuitionCenter.DAL.Models;

namespace TuitionCenter.DAL;

/// <summary>
/// Data access for the subject catalogue.
/// Procedures: StoredProcedures/03_Academics.sql.
/// </summary>
public sealed class SubjectDAL(DbHelper db)
{
    /// <summary>Active subjects ordered by name. Procedure: USP_Tuition_ListActiveSubjects.</summary>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The matching rows; empty when there are none.</returns>
    public Task<List<IdNameResponse>> ListActiveSubjects(CancellationToken ct) =>
        db.QueryAsync("USP_Tuition_ListActiveSubjects", r => new IdNameResponse(r.Int("Id"), r.Str("Name")), ct);

    /// <summary>
    /// One active subject.
    /// Procedure: USP_Tuition_GetActiveSubjectById.
    /// </summary>
    /// <param name="subjectId">The subject id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The subject, or null when it does not exist or is inactive.</returns>
    public Task<Subject?> GetActiveSubjectById(int subjectId, CancellationToken ct) =>
        db.QuerySingleAsync("USP_Tuition_GetActiveSubjectById", MapSubject, ct, Db.In("p_SubjectId", subjectId));

    /// <summary>True when the subject exists and is active. Procedure: USP_Tuition_GetActiveSubjectById.</summary>
    /// <param name="subjectId">The subject id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>True when the condition described above holds; otherwise false.</returns>
    public async Task<bool> IsSubjectActive(int subjectId, CancellationToken ct) => await GetActiveSubjectById(subjectId, ct) is not null;

    /// <summary>
    /// The first subject (active or not) with this name, compared without case.
    /// Procedure: USP_Tuition_GetSubjectByName.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The subject, or null when no subject has that name.</returns>
    public Task<Subject?> GetSubjectByName(string name, CancellationToken ct) =>
        db.QuerySingleAsync("USP_Tuition_GetSubjectByName", MapSubject, ct, Db.In("p_Name", name));

    /// <summary>
    /// True when another active subject has this name (compared without case).
    /// Procedure: USP_Tuition_ActiveSubjectNameExists.
    /// </summary>
    /// <param name="exceptSubjectId">The subject being renamed, or null when creating.</param>
    /// <param name="name">The name.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>True when the condition described above holds; otherwise false.</returns>
    public async Task<bool> ActiveSubjectNameExists(string name, int? exceptSubjectId, CancellationToken ct) =>
        Convert.ToBoolean(await db.ScalarAsync(
            "USP_Tuition_ActiveSubjectNameExists",
            ct,
            Db.In("p_Name", name),
            Db.In("p_ExceptSubjectId", exceptSubjectId)));

    /// <summary>
    /// True when a class or a teacher assignment still uses the subject.
    /// Procedure: USP_Tuition_SubjectIsInUse.
    /// </summary>
    /// <param name="subjectId">The subject id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>True when the condition described above holds; otherwise false.</returns>
    public async Task<bool> SubjectIsInUse(int subjectId, CancellationToken ct) =>
        Convert.ToBoolean(await db.ScalarAsync("USP_Tuition_SubjectIsInUse", ct, Db.In("p_SubjectId", subjectId)));

    /// <summary>
    /// Creates an active subject.
    /// Procedure: USP_Tuition_InsertSubject.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The new subject's id.</returns>
    public async Task<int> InsertSubject(string name, CancellationToken ct)
    {
        var newId = Db.Out("p_NewId", MySqlDbType.Int32);
        await db.ExecuteAsync("USP_Tuition_InsertSubject", ct, Db.In("p_Name", name), newId);
        return Convert.ToInt32(newId.Value);
    }

    /// <summary>Renames a subject. Procedure: USP_Tuition_UpdateSubject.</summary>
    /// <param name="subjectId">The subject id.</param>
    /// <param name="name">The name.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task UpdateSubject(int subjectId, string name, CancellationToken ct) =>
        db.ExecuteAsync("USP_Tuition_UpdateSubject", ct, Db.In("p_SubjectId", subjectId), Db.In("p_Name", name));

    /// <summary>Deactivates a subject. Procedure: USP_Tuition_DeactivateSubject.</summary>
    /// <param name="subjectId">The subject id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>A task that completes when the work is done.</returns>
    public Task DeactivateSubject(int subjectId, CancellationToken ct) =>
        db.ExecuteAsync("USP_Tuition_DeactivateSubject", ct, Db.In("p_SubjectId", subjectId));

    private static Subject MapSubject(System.Data.Common.DbDataReader r)
        => new() { Id = r.Int("Id"), Name = r.Str("Name"), IsActive = r.Bool("IsActive") };
}
