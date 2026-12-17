using TuitionCenter.BAL.Common;
using TuitionCenter.BAL.Models.Requests;
using TuitionCenter.DAL;
using TuitionCenter.DAL.Entities;

namespace TuitionCenter.BAL;

/// <summary>Business rules for the weekly timetable.</summary>
public sealed class TimetableBAL(TimetableDAL timetableDal, ClassDAL classDal, SubjectDAL subjectDal, TeacherDAL teacherDal)
{
    /// <summary>
    /// Lists timetable periods, all or one class's.
    /// DAL: TimetableDAL.ListTimetable (USP_Tuition_ListTimetable).
    /// </summary>
    /// <param name="classId">The class id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> List(int? classId, CancellationToken ct) =>
        ApiReply.Create(200, "Timetable loaded", await timetableDal.ListTimetable(classId, ct));

    /// <summary>
    /// Adds a period.
    /// Validations: day 0-6, start before end, period number 1 or more; class and subject active;
    /// the teacher must be assigned to that class + subject; neither the class nor the teacher may already
    /// have an overlapping period that day (409).
    /// DAL: ClassDAL.IsClassActive, SubjectDAL.IsSubjectActive, TeacherDAL.IsAssignedToSubject,
    /// TimetableDAL.TimetableHasClash, TimetableDAL.InsertTimetableEntry (USP_Tuition_InsertTimetableEntry).
    /// </summary>
    /// <param name="request">The request body.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>201 with the new period.</returns>
    public async Task<ServiceResult> Create(TimetableRequest request, CancellationToken ct)
    {
        if (request.DayOfWeek is < 0 or > 6 || request.StartTime >= request.EndTime || request.PeriodNumber < 1)
            return ApiReply.Fail(400, "Enter a valid day, time range, and period");
        if (!await classDal.IsClassActive(request.ClassRoomId, ct) || !await subjectDal.IsSubjectActive(request.SubjectId, ct))
            return ApiReply.Fail(400, "Select an active class and subject");
        if (!await teacherDal.IsAssignedToSubject(request.TeacherUserId, request.ClassRoomId, request.SubjectId, ct))
            return ApiReply.Fail(400, "Assign this teacher to the class and subject first");
        if (await timetableDal.TimetableHasClash(
            request.DayOfWeek,
            request.ClassRoomId,
            request.TeacherUserId,
            request.StartTime,
            request.EndTime,
            ct))
            return ApiReply.Fail(409, "This class or teacher already has a timetable entry at that time");

        var item = new TimetableEntry
        {
            ClassRoomId = request.ClassRoomId,
            SubjectId = request.SubjectId,
            TeacherUserId = request.TeacherUserId,
            DayOfWeek = request.DayOfWeek,
            StartTime = request.StartTime,
            EndTime = request.EndTime,
            Room = request.Room?.Trim(),
            PeriodNumber = request.PeriodNumber,
        };
        await timetableDal.InsertTimetableEntry(item, ct);
        return ApiReply.Create(201, "Timetable entry created", new
        {
            item.Id,
            item.ClassRoomId,
            item.SubjectId,
            item.TeacherUserId,
            item.DayOfWeek,
            item.StartTime,
            item.EndTime,
            item.Room,
            item.PeriodNumber,
        });
    }

    /// <summary>
    /// Removes a period.
    /// Validation: the period must exist (404).
    /// DAL: TimetableDAL.DeleteTimetableEntry (USP_Tuition_DeleteTimetableEntry).
    /// </summary>
    /// <param name="id">The record id.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> Delete(int id, CancellationToken ct) =>
        await timetableDal.DeleteTimetableEntry(id, ct)
            ? ApiReply.Create(200, "Timetable entry removed")
            : ApiReply.Fail(404, "Timetable entry not found");
}
