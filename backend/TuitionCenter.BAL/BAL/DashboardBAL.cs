using TuitionCenter.BAL.Common;
using TuitionCenter.DAL;

namespace TuitionCenter.BAL;

/// <summary>Headline numbers for the dashboard of each role.</summary>
public sealed class DashboardBAL(
    StudentDAL studentDal,
    TeacherDAL teacherDal,
    ClassDAL classDal,
    FeeDAL feeDal,
    AttendanceDAL attendanceDal)
{
    /// <summary>
    /// Admin: active students, teachers and classes and the last 30 days' collection.
    /// Student: attendance percentage and record count, and fees paid (404 without a student record).
    /// Teacher: number of assigned classes and of active students in them.
    /// DAL: StudentDAL.CountActiveStudents, TeacherDAL.CountActiveTeachers, ClassDAL.CountActiveClasses, FeeDAL.SumPaidSince,
    /// StudentDAL.GetStudentByUserId, AttendanceDAL.ListStudentAttendanceStatuses, FeeDAL.SumPaidByStudent, TeacherDAL.CountTeacherClasses.
    /// </summary>
    /// <param name="userId">The signed-in user's id.</param>
    /// <param name="role">The signed-in user's role: Admin, Teacher or Student.</param>
    /// <param name="ct">Cancels the operation when the request is aborted.</param>
    /// <returns>The result to send: an HTTP status code and the { success, message, data, errors } body.</returns>
    public async Task<ServiceResult> Get(int userId, string role, CancellationToken ct)
    {
        if (role == "Admin")
        {
            return ApiReply.Create(200, "Dashboard loaded", new
            {
                students = await studentDal.CountActiveStudents(null, null, ct),
                teachers = await teacherDal.CountActiveTeachers(ct),
                classes = await classDal.CountActiveClasses(ct),
                monthlyCollection = await feeDal.SumPaidSince(CentreClock.MonthStartUtc, ct)
            });
        }

        if (role == "Student")
        {
            var studentId = (await studentDal.GetStudentByUserId(userId, activeOnly: false, ct))?.Id;
            if (studentId is null) return ApiReply.Fail(404, "Student record not found");
            var statuses = await attendanceDal.ListStudentAttendanceStatuses(studentId.Value, ct);
            var paid = await feeDal.SumPaidByStudent(studentId.Value, ct);
            var attended = statuses.Count(s => s is "Present" or "Late");
            return ApiReply.Create(200, "Dashboard loaded", new
            {
                attendancePercent = statuses.Count == 0 ? 0 : Math.Round(100d * attended / statuses.Count, 1),
                attendanceRecords = statuses.Count,
                feesPaid = paid
            });
        }

        return ApiReply.Create(200, "Dashboard loaded", new
        {
            assignedClasses = await teacherDal.CountTeacherClasses(userId, ct),
            assignedStudents = await studentDal.CountActiveStudents(null, userId, ct)
        });
    }
}
