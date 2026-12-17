-- =====================================================================================
-- Academics module: classes, subjects, the subjects taught in each class, the timetable,
-- exams, exam papers and marks.
-- Tables: tuition_classes, tuition_subjects, tuition_class_subjects, tuition_timetable,
--         tuition_exams, tuition_exam_subjects, tuition_student_marks
-- =====================================================================================
DELIMITER $$

-- --------------------------------------------------------------------- classes ----

-- Active classes with the number of active students in each, ordered by id.
DROP PROCEDURE IF EXISTS USP_Tuition_ListActiveClasses $$
CREATE PROCEDURE USP_Tuition_ListActiveClasses()
BEGIN
    SELECT c.Id, c.Name, c.Section, c.AcademicYear, c.Capacity, c.ClassTeacherId,
           (SELECT COUNT(*) FROM tuition_students s WHERE s.ClassRoomId = c.Id AND s.Status = 'Active') AS Students
    FROM tuition_classes c
    WHERE c.IsActive = 1
    ORDER BY c.Id;
END $$

-- Active classes (id, name, section, year); with p_TeacherUserId only classes that teacher is assigned to.
DROP PROCEDURE IF EXISTS USP_Tuition_ListActiveClassSummaries $$
CREATE PROCEDURE USP_Tuition_ListActiveClassSummaries(IN p_TeacherUserId INT)
BEGIN
    SELECT c.Id, c.Name, c.Section, c.AcademicYear
    FROM tuition_classes c
    WHERE c.IsActive = 1
      AND (p_TeacherUserId IS NULL OR EXISTS(SELECT 1 FROM tuition_teacher_assignments a WHERE a.TeacherUserId = p_TeacherUserId AND a.ClassRoomId = c.Id))
    ORDER BY c.Id;
END $$

-- One active class.
DROP PROCEDURE IF EXISTS USP_Tuition_GetActiveClassById $$
CREATE PROCEDURE USP_Tuition_GetActiveClassById(IN p_ClassRoomId INT)
BEGIN
    SELECT Id, Name, Section, AcademicYear, Capacity, IsActive, ClassTeacherId, UpdatedDate, CreatedDate
    FROM tuition_classes
    WHERE Id = p_ClassRoomId AND IsActive = 1;
END $$

-- Found = 1 when another class already has this name, section and academic year.
DROP PROCEDURE IF EXISTS USP_Tuition_ClassExists $$
CREATE PROCEDURE USP_Tuition_ClassExists(IN p_Name VARCHAR(255), IN p_Section VARCHAR(255), IN p_AcademicYear VARCHAR(255), IN p_ExceptClassRoomId INT)
BEGIN
    SELECT EXISTS(
        SELECT 1 FROM tuition_classes
        WHERE (p_ExceptClassRoomId IS NULL OR Id <> p_ExceptClassRoomId)
          AND Name = p_Name AND Section = p_Section AND AcademicYear = p_AcademicYear
    ) AS Found;
END $$

-- Number of active classes (admin dashboard).
DROP PROCEDURE IF EXISTS USP_Tuition_CountActiveClasses $$
CREATE PROCEDURE USP_Tuition_CountActiveClasses()
BEGIN
    SELECT COUNT(*) AS Total FROM tuition_classes WHERE IsActive = 1;
END $$

-- Creates a class and returns its id in p_NewId.
DROP PROCEDURE IF EXISTS USP_Tuition_InsertClass $$
CREATE PROCEDURE USP_Tuition_InsertClass(
    IN p_Name VARCHAR(255), IN p_Section VARCHAR(255), IN p_AcademicYear VARCHAR(255), IN p_Capacity INT, IN p_ClassTeacherId INT,
    IN p_CreatedDate DATETIME(6), OUT p_NewId INT)
BEGIN
    INSERT INTO tuition_classes (Name, Section, AcademicYear, Capacity, IsActive, ClassTeacherId, CreatedDate)
    VALUES (p_Name, p_Section, p_AcademicYear, p_Capacity, 1, p_ClassTeacherId, p_CreatedDate);
    SET p_NewId = LAST_INSERT_ID();
END $$

-- Saves a class's name, section, year, capacity and class teacher.
DROP PROCEDURE IF EXISTS USP_Tuition_UpdateClass $$
CREATE PROCEDURE USP_Tuition_UpdateClass(
    IN p_ClassRoomId INT, IN p_Name VARCHAR(255), IN p_Section VARCHAR(255), IN p_AcademicYear VARCHAR(255), IN p_Capacity INT,
    IN p_ClassTeacherId INT, IN p_UpdatedDate DATETIME(6))
BEGIN
    UPDATE tuition_classes
    SET Name = p_Name, Section = p_Section, AcademicYear = p_AcademicYear, Capacity = p_Capacity,
        ClassTeacherId = p_ClassTeacherId, UpdatedDate = p_UpdatedDate
    WHERE Id = p_ClassRoomId;
END $$

-- Deactivates a class.
DROP PROCEDURE IF EXISTS USP_Tuition_DeactivateClass $$
CREATE PROCEDURE USP_Tuition_DeactivateClass(IN p_ClassRoomId INT, IN p_UpdatedDate DATETIME(6))
BEGIN
    UPDATE tuition_classes SET IsActive = 0, UpdatedDate = p_UpdatedDate WHERE Id = p_ClassRoomId;
END $$

-- -------------------------------------------------------------- class subjects ----

-- The active subjects taught in a class, ordered by name.
DROP PROCEDURE IF EXISTS USP_Tuition_ListClassSubjects $$
CREATE PROCEDURE USP_Tuition_ListClassSubjects(IN p_ClassRoomId INT)
BEGIN
    SELECT s.Id, s.Name
    FROM tuition_class_subjects cs
    JOIN tuition_subjects s ON s.Id = cs.SubjectId AND s.IsActive = 1
    WHERE cs.ClassRoomId = p_ClassRoomId
    ORDER BY s.Name;
END $$

-- Found = 1 when the subject is taught in the class.
DROP PROCEDURE IF EXISTS USP_Tuition_ClassHasSubject $$
CREATE PROCEDURE USP_Tuition_ClassHasSubject(IN p_ClassRoomId INT, IN p_SubjectId INT)
BEGIN
    SELECT EXISTS(SELECT 1 FROM tuition_class_subjects WHERE ClassRoomId = p_ClassRoomId AND SubjectId = p_SubjectId) AS Found;
END $$

-- Adds a subject to a class.
DROP PROCEDURE IF EXISTS USP_Tuition_InsertClassSubject $$
CREATE PROCEDURE USP_Tuition_InsertClassSubject(IN p_ClassRoomId INT, IN p_SubjectId INT)
BEGIN
    INSERT INTO tuition_class_subjects (ClassRoomId, SubjectId) VALUES (p_ClassRoomId, p_SubjectId);
END $$

-- -------------------------------------------------------------------- subjects ----

-- Active subjects, ordered by name.
DROP PROCEDURE IF EXISTS USP_Tuition_ListActiveSubjects $$
CREATE PROCEDURE USP_Tuition_ListActiveSubjects()
BEGIN
    SELECT Id, Name FROM tuition_subjects WHERE IsActive = 1 ORDER BY Name;
END $$

-- One active subject.
DROP PROCEDURE IF EXISTS USP_Tuition_GetActiveSubjectById $$
CREATE PROCEDURE USP_Tuition_GetActiveSubjectById(IN p_SubjectId INT)
BEGIN
    SELECT Id, Name, IsActive FROM tuition_subjects WHERE Id = p_SubjectId AND IsActive = 1;
END $$

-- The first subject (active or not) with this name, compared case-insensitively.
DROP PROCEDURE IF EXISTS USP_Tuition_GetSubjectByName $$
CREATE PROCEDURE USP_Tuition_GetSubjectByName(IN p_Name LONGTEXT)
BEGIN
    SELECT Id, Name, IsActive FROM tuition_subjects WHERE LOWER(Name) = LOWER(p_Name) ORDER BY Id LIMIT 1;
END $$

-- Found = 1 when another active subject already has this name (case-insensitive).
DROP PROCEDURE IF EXISTS USP_Tuition_ActiveSubjectNameExists $$
CREATE PROCEDURE USP_Tuition_ActiveSubjectNameExists(IN p_Name LONGTEXT, IN p_ExceptSubjectId INT)
BEGIN
    SELECT EXISTS(
        SELECT 1 FROM tuition_subjects
        WHERE (p_ExceptSubjectId IS NULL OR Id <> p_ExceptSubjectId) AND LOWER(Name) = LOWER(p_Name) AND IsActive = 1
    ) AS Found;
END $$

-- Found = 1 when a class or a teacher assignment still uses the subject.
DROP PROCEDURE IF EXISTS USP_Tuition_SubjectIsInUse $$
CREATE PROCEDURE USP_Tuition_SubjectIsInUse(IN p_SubjectId INT)
BEGIN
    SELECT (EXISTS(SELECT 1 FROM tuition_class_subjects WHERE SubjectId = p_SubjectId)
         OR EXISTS(SELECT 1 FROM tuition_teacher_assignments WHERE SubjectId = p_SubjectId)) AS Found;
END $$

-- Creates an active subject and returns its id in p_NewId.
DROP PROCEDURE IF EXISTS USP_Tuition_InsertSubject $$
CREATE PROCEDURE USP_Tuition_InsertSubject(IN p_Name LONGTEXT, OUT p_NewId INT)
BEGIN
    INSERT INTO tuition_subjects (Name, IsActive) VALUES (p_Name, 1);
    SET p_NewId = LAST_INSERT_ID();
END $$

-- Renames a subject.
DROP PROCEDURE IF EXISTS USP_Tuition_UpdateSubject $$
CREATE PROCEDURE USP_Tuition_UpdateSubject(IN p_SubjectId INT, IN p_Name LONGTEXT)
BEGIN
    UPDATE tuition_subjects SET Name = p_Name WHERE Id = p_SubjectId;
END $$

-- Deactivates a subject.
DROP PROCEDURE IF EXISTS USP_Tuition_DeactivateSubject $$
CREATE PROCEDURE USP_Tuition_DeactivateSubject(IN p_SubjectId INT)
BEGIN
    UPDATE tuition_subjects SET IsActive = 0 WHERE Id = p_SubjectId;
END $$

-- ------------------------------------------------------------------- timetable ----

-- Timetable periods (all, or one class) with class and subject names, by day then start time.
DROP PROCEDURE IF EXISTS USP_Tuition_ListTimetable $$
CREATE PROCEDURE USP_Tuition_ListTimetable(IN p_ClassRoomId INT)
BEGIN
    SELECT t.Id, t.ClassRoomId, c.Name AS ClassName, c.Section, t.TeacherUserId, s.Id AS SubjectId, s.Name AS Subject,
           t.DayOfWeek, t.StartTime, t.EndTime, t.Room, t.PeriodNumber
    FROM tuition_timetable t
    JOIN tuition_classes c ON c.Id = t.ClassRoomId
    JOIN tuition_subjects s ON s.Id = t.SubjectId
    WHERE p_ClassRoomId IS NULL OR t.ClassRoomId = p_ClassRoomId
    ORDER BY t.DayOfWeek, t.StartTime;
END $$

-- A class's timetable with subject and teacher names (student portal).
DROP PROCEDURE IF EXISTS USP_Tuition_ListClassTimetable $$
CREATE PROCEDURE USP_Tuition_ListClassTimetable(IN p_ClassRoomId INT)
BEGIN
    SELECT t.Id, t.ClassRoomId, s.Name AS Subject, CONCAT(u.FirstName, ' ', u.LastName) AS Teacher,
           t.DayOfWeek, t.StartTime, t.EndTime, t.Room, t.PeriodNumber
    FROM tuition_timetable t
    JOIN tuition_subjects s ON s.Id = t.SubjectId
    JOIN tuition_users u ON u.Id = t.TeacherUserId
    WHERE t.ClassRoomId = p_ClassRoomId
    ORDER BY t.DayOfWeek, t.StartTime;
END $$

-- A teacher's periods in the classes they are assigned to (teacher portal).
DROP PROCEDURE IF EXISTS USP_Tuition_ListTeacherTimetable $$
CREATE PROCEDURE USP_Tuition_ListTeacherTimetable(IN p_TeacherUserId INT)
BEGIN
    SELECT t.Id, t.ClassRoomId, c.Name AS ClassName, c.Section, s.Name AS Subject,
           t.DayOfWeek, t.StartTime, t.EndTime, t.Room, t.PeriodNumber
    FROM tuition_timetable t
    JOIN tuition_classes c ON c.Id = t.ClassRoomId
    JOIN tuition_subjects s ON s.Id = t.SubjectId
    WHERE t.TeacherUserId = p_TeacherUserId
      AND t.ClassRoomId IN (SELECT a.ClassRoomId FROM tuition_teacher_assignments a WHERE a.TeacherUserId = p_TeacherUserId)
    ORDER BY t.DayOfWeek, t.StartTime;
END $$

-- Found = 1 when the class or the teacher already has a period overlapping the time on that day.
DROP PROCEDURE IF EXISTS USP_Tuition_TimetableHasClash $$
CREATE PROCEDURE USP_Tuition_TimetableHasClash(
    IN p_DayOfWeek INT, IN p_ClassRoomId INT, IN p_TeacherUserId INT, IN p_StartTime TIME(6), IN p_EndTime TIME(6))
BEGIN
    SELECT EXISTS(
        SELECT 1 FROM tuition_timetable
        WHERE DayOfWeek = p_DayOfWeek AND (ClassRoomId = p_ClassRoomId OR TeacherUserId = p_TeacherUserId)
          AND p_StartTime < EndTime AND p_EndTime > StartTime
    ) AS Found;
END $$

-- Adds a timetable period and returns its id in p_NewId.
DROP PROCEDURE IF EXISTS USP_Tuition_InsertTimetableEntry $$
CREATE PROCEDURE USP_Tuition_InsertTimetableEntry(
    IN p_ClassRoomId INT, IN p_SubjectId INT, IN p_TeacherUserId INT, IN p_DayOfWeek INT, IN p_StartTime TIME(6), IN p_EndTime TIME(6),
    IN p_Room LONGTEXT, IN p_PeriodNumber INT, OUT p_NewId INT)
BEGIN
    INSERT INTO tuition_timetable (ClassRoomId, SubjectId, TeacherUserId, DayOfWeek, StartTime, EndTime, Room, PeriodNumber)
    VALUES (p_ClassRoomId, p_SubjectId, p_TeacherUserId, p_DayOfWeek, p_StartTime, p_EndTime, p_Room, p_PeriodNumber);
    SET p_NewId = LAST_INSERT_ID();
END $$

-- Removes a timetable period. Affected = 0 when it does not exist.
DROP PROCEDURE IF EXISTS USP_Tuition_DeleteTimetableEntry $$
CREATE PROCEDURE USP_Tuition_DeleteTimetableEntry(IN p_TimetableId INT)
BEGIN
    DELETE FROM tuition_timetable WHERE Id = p_TimetableId;
    SELECT ROW_COUNT() AS Affected;
END $$

-- ----------------------------------------------------------------------- exams ----

-- Exams with class names, ordered by exam date. Filters (optional): one class; only published;
-- only the classes a teacher is assigned to.
DROP PROCEDURE IF EXISTS USP_Tuition_ListExams $$
CREATE PROCEDURE USP_Tuition_ListExams(IN p_ClassRoomId INT, IN p_PublishedOnly TINYINT, IN p_TeacherUserId INT)
BEGIN
    SELECT e.Id, e.ClassRoomId, c.Name AS ClassName, c.Section, e.Name, e.ExamDate, e.IsPublished, e.CreatedDate
    FROM tuition_exams e
    JOIN tuition_classes c ON c.Id = e.ClassRoomId
    WHERE (p_ClassRoomId IS NULL OR e.ClassRoomId = p_ClassRoomId)
      AND (p_PublishedOnly = 0 OR e.IsPublished = 1)
      AND (p_TeacherUserId IS NULL OR e.ClassRoomId IN (SELECT a.ClassRoomId FROM tuition_teacher_assignments a WHERE a.TeacherUserId = p_TeacherUserId))
    ORDER BY e.ExamDate;
END $$

-- One exam.
DROP PROCEDURE IF EXISTS USP_Tuition_GetExamById $$
CREATE PROCEDURE USP_Tuition_GetExamById(IN p_ExamId INT)
BEGIN
    SELECT Id, ClassRoomId, Name, ExamDate, IsPublished, CreatedByUserId, CreatedDate FROM tuition_exams WHERE Id = p_ExamId;
END $$

-- Creates an unpublished exam and returns its id in p_NewId.
DROP PROCEDURE IF EXISTS USP_Tuition_InsertExam $$
CREATE PROCEDURE USP_Tuition_InsertExam(
    IN p_ClassRoomId INT, IN p_Name LONGTEXT, IN p_ExamDate DATE, IN p_CreatedByUserId INT, IN p_CreatedDate DATETIME(6), OUT p_NewId INT)
BEGIN
    INSERT INTO tuition_exams (ClassRoomId, Name, ExamDate, IsPublished, CreatedByUserId, CreatedDate)
    VALUES (p_ClassRoomId, p_Name, p_ExamDate, 0, p_CreatedByUserId, p_CreatedDate);
    SET p_NewId = LAST_INSERT_ID();
END $$

-- Publishes an exam so students can see its results.
DROP PROCEDURE IF EXISTS USP_Tuition_PublishExam $$
CREATE PROCEDURE USP_Tuition_PublishExam(IN p_ExamId INT)
BEGIN
    UPDATE tuition_exams SET IsPublished = 1 WHERE Id = p_ExamId;
END $$

-- Found = 1 when the exam has a paper for this subject (any subject when p_SubjectId is NULL).
DROP PROCEDURE IF EXISTS USP_Tuition_ExamHasPaper $$
CREATE PROCEDURE USP_Tuition_ExamHasPaper(IN p_ExamId INT, IN p_SubjectId INT)
BEGIN
    SELECT EXISTS(SELECT 1 FROM tuition_exam_subjects WHERE ExamId = p_ExamId AND (p_SubjectId IS NULL OR SubjectId = p_SubjectId)) AS Found;
END $$

-- One exam paper: its maximum marks and the exam's class.
DROP PROCEDURE IF EXISTS USP_Tuition_GetExamPaper $$
CREATE PROCEDURE USP_Tuition_GetExamPaper(IN p_ExamId INT, IN p_SubjectId INT)
BEGIN
    SELECT es.MaximumMarks, e.ClassRoomId
    FROM tuition_exam_subjects es
    JOIN tuition_exams e ON e.Id = es.ExamId
    WHERE es.ExamId = p_ExamId AND es.SubjectId = p_SubjectId;
END $$

-- Adds a subject paper to an exam and returns its id in p_NewId.
DROP PROCEDURE IF EXISTS USP_Tuition_InsertExamPaper $$
CREATE PROCEDURE USP_Tuition_InsertExamPaper(IN p_ExamId INT, IN p_SubjectId INT, IN p_MaximumMarks DECIMAL(8,2), OUT p_NewId INT)
BEGIN
    INSERT INTO tuition_exam_subjects (ExamId, SubjectId, MaximumMarks) VALUES (p_ExamId, p_SubjectId, p_MaximumMarks);
    SET p_NewId = LAST_INSERT_ID();
END $$

-- Saves a student's marks for one exam paper: inserts them, or overwrites the existing marks.
-- Returns the mark's id in p_MarkId.
DROP PROCEDURE IF EXISTS USP_Tuition_SaveStudentMark $$
CREATE PROCEDURE USP_Tuition_SaveStudentMark(
    IN p_ExamId INT, IN p_StudentId INT, IN p_SubjectId INT, IN p_Marks DECIMAL(8,2), IN p_Remarks LONGTEXT, OUT p_MarkId INT)
BEGIN
    SET p_MarkId = (SELECT Id FROM tuition_student_marks WHERE ExamId = p_ExamId AND StudentId = p_StudentId AND SubjectId = p_SubjectId);
    IF p_MarkId IS NULL THEN
        INSERT INTO tuition_student_marks (ExamId, StudentId, SubjectId, Marks, Remarks) VALUES (p_ExamId, p_StudentId, p_SubjectId, p_Marks, p_Remarks);
        SET p_MarkId = LAST_INSERT_ID();
    ELSE
        UPDATE tuition_student_marks SET Marks = p_Marks, Remarks = p_Remarks WHERE Id = p_MarkId;
    END IF;
END $$

-- A student's marks in published exams, with exam, subject and maximum marks.
DROP PROCEDURE IF EXISTS USP_Tuition_ListStudentPublishedResults $$
CREATE PROCEDURE USP_Tuition_ListStudentPublishedResults(IN p_StudentId INT)
BEGIN
    SELECT e.Name AS Exam, e.ExamDate, m.Marks, m.Remarks, s.Name AS Subject, es.MaximumMarks
    FROM tuition_student_marks m
    JOIN tuition_exams e ON e.Id = m.ExamId AND e.IsPublished = 1
    JOIN tuition_exam_subjects es ON es.ExamId = m.ExamId AND es.SubjectId = m.SubjectId
    JOIN tuition_subjects s ON s.Id = m.SubjectId
    WHERE m.StudentId = p_StudentId
    ORDER BY m.Id;
END $$

DELIMITER ;
