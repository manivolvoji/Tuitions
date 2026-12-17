-- =====================================================================================
-- Attendance module: student daily attendance and teacher check-in / check-out.
-- Tables: tuition_attendance (unique StudentId + Date),
--         tuition_teacher_attendance (unique TeacherUserId + Date)
-- =====================================================================================
DELIMITER $$

-- ---------------------------------------------------------- student attendance ----

-- Saved attendance for some students on one day, with the marker's name (NULL when that user is gone).
-- p_StudentIds: comma-separated student ids.
DROP PROCEDURE IF EXISTS USP_Tuition_ListAttendanceForDay $$
CREATE PROCEDURE USP_Tuition_ListAttendanceForDay(IN p_Date DATE, IN p_StudentIds LONGTEXT)
BEGIN
    SELECT a.Id, a.StudentId, a.Status, CONCAT(u.FirstName, ' ', u.LastName) AS MarkedBy
    FROM tuition_attendance a
    LEFT JOIN tuition_users u ON u.Id = a.MarkedByUserId
    WHERE a.Date = p_Date AND FIND_IN_SET(a.StudentId, p_StudentIds);
END $$

-- Inserts or updates one student's attendance for one day. Returns the record id in p_Id and the
-- status it had before in p_PriorStatus (NULL when it was not marked).
DROP PROCEDURE IF EXISTS USP_Tuition_SaveAttendance $$
CREATE PROCEDURE USP_Tuition_SaveAttendance(
    IN p_StudentId INT, IN p_Date DATE, IN p_Status LONGTEXT, IN p_MarkedByUserId INT, OUT p_Id INT, OUT p_PriorStatus VARCHAR(20))
BEGIN
    SET p_Id = NULL, p_PriorStatus = NULL;
    SELECT Id, Status INTO p_Id, p_PriorStatus FROM tuition_attendance WHERE StudentId = p_StudentId AND Date = p_Date;
    IF p_Id IS NULL THEN
        INSERT INTO tuition_attendance (StudentId, Date, Status, MarkedByUserId) VALUES (p_StudentId, p_Date, p_Status, p_MarkedByUserId);
        SET p_Id = LAST_INSERT_ID();
    ELSE
        UPDATE tuition_attendance SET Status = p_Status, MarkedByUserId = p_MarkedByUserId WHERE Id = p_Id;
    END IF;
END $$

-- One student's attendance, newest first, optionally between two dates, at most p_Take rows.
DROP PROCEDURE IF EXISTS USP_Tuition_ListStudentAttendance $$
CREATE PROCEDURE USP_Tuition_ListStudentAttendance(IN p_StudentId INT, IN p_FromDate DATE, IN p_ToDate DATE, IN p_Take INT)
BEGIN
    SELECT Date, Status
    FROM tuition_attendance
    WHERE StudentId = p_StudentId
      AND (p_FromDate IS NULL OR Date >= p_FromDate)
      AND (p_ToDate IS NULL OR Date <= p_ToDate)
    ORDER BY Date DESC
    LIMIT p_Take;
END $$

-- Every attendance status a student has (for overall percentages).
DROP PROCEDURE IF EXISTS USP_Tuition_ListStudentAttendanceStatuses $$
CREATE PROCEDURE USP_Tuition_ListStudentAttendanceStatuses(IN p_StudentId INT)
BEGIN
    SELECT Status FROM tuition_attendance WHERE StudentId = p_StudentId;
END $$

-- Attendance of some students between two dates (monthly summaries). p_StudentIds: comma-separated.
DROP PROCEDURE IF EXISTS USP_Tuition_ListAttendanceForStudents $$
CREATE PROCEDURE USP_Tuition_ListAttendanceForStudents(IN p_StudentIds LONGTEXT, IN p_FromDate DATE, IN p_ToDate DATE)
BEGIN
    SELECT StudentId, Date, Status
    FROM tuition_attendance
    WHERE FIND_IN_SET(StudentId, p_StudentIds) AND Date >= p_FromDate AND Date <= p_ToDate;
END $$

-- ---------------------------------------------------------- teacher attendance ----

-- Teacher attendance rows. Filters (all optional): one teacher; teachers in a comma-separated list;
-- from / to dates. Newest date first.
DROP PROCEDURE IF EXISTS USP_Tuition_ListTeacherAttendance $$
CREATE PROCEDURE USP_Tuition_ListTeacherAttendance(IN p_TeacherUserId INT, IN p_TeacherUserIds LONGTEXT, IN p_FromDate DATE, IN p_ToDate DATE)
BEGIN
    SELECT Id, TeacherUserId, Date, Status, CheckInAtUtc, CheckOutAtUtc, Remarks, MarkedByUserId, UpdatedAtUtc
    FROM tuition_teacher_attendance
    WHERE (p_TeacherUserId IS NULL OR TeacherUserId = p_TeacherUserId)
      AND (p_TeacherUserIds IS NULL OR FIND_IN_SET(TeacherUserId, p_TeacherUserIds))
      AND (p_FromDate IS NULL OR Date >= p_FromDate)
      AND (p_ToDate IS NULL OR Date <= p_ToDate)
    ORDER BY Date DESC;
END $$

-- Adds a teacher's record for a day and returns its id in p_NewId. Fails with a duplicate-key
-- error when the teacher already has a record that day (e.g. a double-clicked check-in).
DROP PROCEDURE IF EXISTS USP_Tuition_InsertTeacherAttendance $$
CREATE PROCEDURE USP_Tuition_InsertTeacherAttendance(
    IN p_TeacherUserId INT, IN p_Date DATE, IN p_Status VARCHAR(20), IN p_CheckInAtUtc DATETIME(6), IN p_CheckOutAtUtc DATETIME(6),
    IN p_Remarks VARCHAR(300), IN p_MarkedByUserId INT, IN p_UpdatedAtUtc DATETIME(6), OUT p_NewId BIGINT)
BEGIN
    INSERT INTO tuition_teacher_attendance (TeacherUserId, Date, Status, CheckInAtUtc, CheckOutAtUtc, Remarks, MarkedByUserId, UpdatedAtUtc)
    VALUES (p_TeacherUserId, p_Date, p_Status, p_CheckInAtUtc, p_CheckOutAtUtc, p_Remarks, p_MarkedByUserId, p_UpdatedAtUtc);
    SET p_NewId = LAST_INSERT_ID();
END $$

-- Saves every field of an existing teacher record.
DROP PROCEDURE IF EXISTS USP_Tuition_UpdateTeacherAttendance $$
CREATE PROCEDURE USP_Tuition_UpdateTeacherAttendance(
    IN p_Id BIGINT, IN p_Status VARCHAR(20), IN p_CheckInAtUtc DATETIME(6), IN p_CheckOutAtUtc DATETIME(6), IN p_Remarks VARCHAR(300),
    IN p_MarkedByUserId INT, IN p_UpdatedAtUtc DATETIME(6))
BEGIN
    UPDATE tuition_teacher_attendance
    SET Status = p_Status, CheckInAtUtc = p_CheckInAtUtc, CheckOutAtUtc = p_CheckOutAtUtc, Remarks = p_Remarks,
        MarkedByUserId = p_MarkedByUserId, UpdatedAtUtc = p_UpdatedAtUtc
    WHERE Id = p_Id;
END $$

DELIMITER ;
