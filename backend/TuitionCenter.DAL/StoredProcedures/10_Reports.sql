-- =====================================================================================
-- Reports and audit module: admin report summaries, CSV exports, and the audit log of
-- write requests.
-- Tables: read from most tuition_* tables; writes tuition_audit_logs.
-- =====================================================================================
DELIMITER $$

-- ---------------------------------------------------------------------- reports ----

-- Active classes with their number of active students, by name then section.
DROP PROCEDURE IF EXISTS USP_Tuition_ReportEnrollmentByClass $$
CREATE PROCEDURE USP_Tuition_ReportEnrollmentByClass()
BEGIN
    SELECT c.Name, c.Section, (SELECT COUNT(*) FROM tuition_students s WHERE s.ClassRoomId = c.Id AND s.Status = 'Active') AS Enrolled
    FROM tuition_classes c
    WHERE c.IsActive = 1
    ORDER BY c.Name, c.Section;
END $$

-- Active students with class and parent details, by class name, last name, first name.
DROP PROCEDURE IF EXISTS USP_Tuition_ReportActiveStudents $$
CREATE PROCEDURE USP_Tuition_ReportActiveStudents()
BEGIN
    SELECT s.AdmissionNumber, u.FirstName, u.LastName, u.Email, c.Name AS ClassName, c.Section, s.ParentName, s.ParentPhone, s.ParentEmail
    FROM tuition_students s
    JOIN tuition_users u ON u.Id = s.UserId
    JOIN tuition_classes c ON c.Id = s.ClassRoomId
    WHERE s.Status = 'Active'
    ORDER BY c.Name, u.LastName, u.FirstName;
END $$

-- Every fee payment with the student's admission number and name, newest first.
DROP PROCEDURE IF EXISTS USP_Tuition_ReportPayments $$
CREATE PROCEDURE USP_Tuition_ReportPayments()
BEGIN
    SELECT p.ReceiptNumber, s.AdmissionNumber, u.FirstName, u.LastName, p.Amount, p.Month, p.Method, p.PaidAt
    FROM tuition_fee_payments p
    JOIN tuition_students s ON s.Id = p.StudentId
    JOIN tuition_users u ON u.Id = s.UserId
    ORDER BY p.PaidAt DESC;
END $$

-- Every teacher, by last then first name.
DROP PROCEDURE IF EXISTS USP_Tuition_ReportTeachers $$
CREATE PROCEDURE USP_Tuition_ReportTeachers()
BEGIN
    SELECT EmployeeNumber, FirstName, LastName, Email, Phone, Specialization, IsActive
    FROM tuition_users
    WHERE Role = 'Teacher'
    ORDER BY LastName, FirstName;
END $$

-- Every student attendance record, by date, class name, last name.
DROP PROCEDURE IF EXISTS USP_Tuition_ReportAttendance $$
CREATE PROCEDURE USP_Tuition_ReportAttendance()
BEGIN
    SELECT a.Date, a.Status, s.AdmissionNumber, u.FirstName, u.LastName, c.Name AS ClassName, c.Section
    FROM tuition_attendance a
    JOIN tuition_students s ON s.Id = a.StudentId
    JOIN tuition_users u ON u.Id = s.UserId
    JOIN tuition_classes c ON c.Id = s.ClassRoomId
    ORDER BY a.Date, c.Name, u.LastName;
END $$

-- Every mark with exam, paper maximum, student and subject, by exam name, admission number, subject.
DROP PROCEDURE IF EXISTS USP_Tuition_ReportExamMarks $$
CREATE PROCEDURE USP_Tuition_ReportExamMarks()
BEGIN
    SELECT e.Name AS Exam, e.ExamDate, s.AdmissionNumber, u.FirstName, u.LastName, sub.Name AS Subject, m.Marks, es.MaximumMarks, m.Remarks
    FROM tuition_student_marks m
    JOIN tuition_exams e ON e.Id = m.ExamId
    JOIN tuition_exam_subjects es ON es.ExamId = m.ExamId AND es.SubjectId = m.SubjectId
    JOIN tuition_students s ON s.Id = m.StudentId
    JOIN tuition_users u ON u.Id = s.UserId
    JOIN tuition_subjects sub ON sub.Id = m.SubjectId
    ORDER BY e.Name, s.AdmissionNumber, sub.Name;
END $$

-- Marks from published exams with the paper's maximum and the exam's class (class performance report).
DROP PROCEDURE IF EXISTS USP_Tuition_ReportPublishedMarks $$
CREATE PROCEDURE USP_Tuition_ReportPublishedMarks()
BEGIN
    SELECT e.ClassRoomId, m.StudentId, m.Marks, es.MaximumMarks
    FROM tuition_student_marks m
    JOIN tuition_exams e ON e.Id = m.ExamId AND e.IsPublished = 1
    JOIN tuition_exam_subjects es ON es.ExamId = m.ExamId AND es.SubjectId = m.SubjectId;
END $$

-- -------------------------------------------------------------------- audit log ----

-- Records one write request.
DROP PROCEDURE IF EXISTS USP_Tuition_InsertAuditLog $$
CREATE PROCEDURE USP_Tuition_InsertAuditLog(
    IN p_UserId INT, IN p_Action LONGTEXT, IN p_Entity LONGTEXT, IN p_EntityId LONGTEXT, IN p_Details LONGTEXT, IN p_CreatedDate DATETIME(6))
BEGIN
    INSERT INTO tuition_audit_logs (UserId, Action, Entity, EntityId, Details, CreatedDate)
    VALUES (p_UserId, p_Action, p_Entity, p_EntityId, p_Details, p_CreatedDate);
END $$

-- One page of audit events, newest first, optionally for one user and/or one action (HTTP method).
-- Actor is the user's e-mail (NULL when the user is unknown). Result set 1: Total. Result set 2: the page.
DROP PROCEDURE IF EXISTS USP_Tuition_ListAuditLogs $$
CREATE PROCEDURE USP_Tuition_ListAuditLogs(IN p_UserId INT, IN p_Action LONGTEXT, IN p_Skip INT, IN p_Take INT)
BEGIN
    SELECT COUNT(*) AS Total
    FROM tuition_audit_logs x
    WHERE (p_UserId IS NULL OR x.UserId = p_UserId) AND (p_Action IS NULL OR x.Action = p_Action);

    SELECT x.Id, x.UserId, (SELECT u.Email FROM tuition_users u WHERE u.Id = x.UserId LIMIT 1) AS Actor,
           x.Action, x.Entity, x.EntityId, x.Details, x.CreatedDate
    FROM tuition_audit_logs x
    WHERE (p_UserId IS NULL OR x.UserId = p_UserId) AND (p_Action IS NULL OR x.Action = p_Action)
    ORDER BY x.CreatedDate DESC
    LIMIT p_Skip, p_Take;
END $$

DELIMITER ;
