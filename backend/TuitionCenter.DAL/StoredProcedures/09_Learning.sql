-- =====================================================================================
-- Learning module: homework, homework submissions, study materials, and the checks that
-- decide who may download an uploaded file.
-- Tables: tuition_homework, tuition_homework_submissions (unique HomeworkId + StudentId),
--         tuition_study_materials
-- =====================================================================================
DELIMITER $$

-- -------------------------------------------------------------------- homework ----

-- One homework; with p_ClassRoomId only when it belongs to that class.
DROP PROCEDURE IF EXISTS USP_Tuition_GetHomeworkById $$
CREATE PROCEDURE USP_Tuition_GetHomeworkById(IN p_HomeworkId INT, IN p_ClassRoomId INT)
BEGIN
    SELECT Id, ClassRoomId, SubjectId, Title, Description, DueDate, AttachmentUrl, CreatedByUserId, CreatedDate
    FROM tuition_homework
    WHERE Id = p_HomeworkId AND (p_ClassRoomId IS NULL OR ClassRoomId = p_ClassRoomId);
END $$

-- A class's homework with the subject name and this student's submission (Sub* columns NULL when
-- not submitted), ordered by due date.
DROP PROCEDURE IF EXISTS USP_Tuition_ListStudentHomework $$
CREATE PROCEDURE USP_Tuition_ListStudentHomework(IN p_ClassRoomId INT, IN p_StudentId INT)
BEGIN
    SELECT h.Id, h.Title, h.Description, h.DueDate, h.AttachmentUrl, s.Name AS Subject, h.CreatedDate,
           sub.Id AS SubId, sub.SubmittedAt AS SubSubmittedAt, sub.Status AS SubStatus, sub.Remarks AS SubRemarks,
           sub.AttachmentUrl AS SubAttachmentUrl, sub.Marks AS SubMarks, sub.Feedback AS SubFeedback
    FROM tuition_homework h
    JOIN tuition_subjects s ON s.Id = h.SubjectId
    LEFT JOIN tuition_homework_submissions sub ON sub.HomeworkId = h.Id AND sub.StudentId = p_StudentId
    WHERE h.ClassRoomId = p_ClassRoomId
    ORDER BY h.DueDate;
END $$

-- Homework of every class the teacher is assigned to, newest first.
DROP PROCEDURE IF EXISTS USP_Tuition_ListTeacherHomework $$
CREATE PROCEDURE USP_Tuition_ListTeacherHomework(IN p_TeacherUserId INT)
BEGIN
    SELECT h.Id, h.ClassRoomId, c.Name AS ClassName, h.SubjectId, s.Name AS Subject, h.Title, h.Description, h.DueDate, h.AttachmentUrl, h.CreatedDate
    FROM tuition_homework h
    JOIN tuition_classes c ON c.Id = h.ClassRoomId
    JOIN tuition_subjects s ON s.Id = h.SubjectId
    WHERE h.ClassRoomId IN (SELECT a.ClassRoomId FROM tuition_teacher_assignments a WHERE a.TeacherUserId = p_TeacherUserId)
    ORDER BY h.CreatedDate DESC;
END $$

-- Sets homework and returns its id in p_NewId.
DROP PROCEDURE IF EXISTS USP_Tuition_InsertHomework $$
CREATE PROCEDURE USP_Tuition_InsertHomework(
    IN p_ClassRoomId INT, IN p_SubjectId INT, IN p_Title LONGTEXT, IN p_Description LONGTEXT, IN p_DueDate DATE, IN p_AttachmentUrl LONGTEXT,
    IN p_CreatedByUserId INT, IN p_CreatedDate DATETIME(6), OUT p_NewId INT)
BEGIN
    INSERT INTO tuition_homework (ClassRoomId, SubjectId, Title, Description, DueDate, AttachmentUrl, CreatedByUserId, CreatedDate)
    VALUES (p_ClassRoomId, p_SubjectId, p_Title, p_Description, p_DueDate, p_AttachmentUrl, p_CreatedByUserId, p_CreatedDate);
    SET p_NewId = LAST_INSERT_ID();
END $$

-- ------------------------------------------------------------- submissions ----

-- One submission, by its id, or by homework + student when p_SubmissionId is NULL.
DROP PROCEDURE IF EXISTS USP_Tuition_GetHomeworkSubmission $$
CREATE PROCEDURE USP_Tuition_GetHomeworkSubmission(IN p_SubmissionId INT, IN p_HomeworkId INT, IN p_StudentId INT)
BEGIN
    SELECT Id, HomeworkId, StudentId, SubmittedAt, AttachmentUrl, Remarks, Marks, Feedback, Status
    FROM tuition_homework_submissions
    WHERE (p_SubmissionId IS NOT NULL AND Id = p_SubmissionId)
       OR (p_SubmissionId IS NULL AND HomeworkId = p_HomeworkId AND StudentId = p_StudentId);
END $$

-- A homework's submissions with student names, by last then first name.
DROP PROCEDURE IF EXISTS USP_Tuition_ListHomeworkSubmissions $$
CREATE PROCEDURE USP_Tuition_ListHomeworkSubmissions(IN p_HomeworkId INT)
BEGIN
    SELECT sub.Id, sub.StudentId, st.AdmissionNumber, u.FirstName, u.LastName, sub.SubmittedAt, sub.AttachmentUrl, sub.Remarks, sub.Marks, sub.Feedback, sub.Status
    FROM tuition_homework_submissions sub
    JOIN tuition_students st ON st.Id = sub.StudentId
    JOIN tuition_users u ON u.Id = st.UserId
    WHERE sub.HomeworkId = p_HomeworkId
    ORDER BY u.LastName, u.FirstName;
END $$

-- Inserts a submission, or replaces the answer of the student's existing one. Returns its id in p_Id.
DROP PROCEDURE IF EXISTS USP_Tuition_SaveHomeworkSubmission $$
CREATE PROCEDURE USP_Tuition_SaveHomeworkSubmission(
    IN p_HomeworkId INT, IN p_StudentId INT, IN p_AttachmentUrl LONGTEXT, IN p_Remarks LONGTEXT, IN p_SubmittedAt DATETIME(6), IN p_Status LONGTEXT, OUT p_Id INT)
BEGIN
    SET p_Id = (SELECT Id FROM tuition_homework_submissions WHERE HomeworkId = p_HomeworkId AND StudentId = p_StudentId);
    IF p_Id IS NULL THEN
        INSERT INTO tuition_homework_submissions (HomeworkId, StudentId, SubmittedAt, AttachmentUrl, Remarks, Status)
        VALUES (p_HomeworkId, p_StudentId, p_SubmittedAt, p_AttachmentUrl, p_Remarks, p_Status);
        SET p_Id = LAST_INSERT_ID();
    ELSE
        UPDATE tuition_homework_submissions
        SET AttachmentUrl = p_AttachmentUrl, Remarks = p_Remarks, SubmittedAt = p_SubmittedAt, Status = p_Status
        WHERE Id = p_Id;
    END IF;
END $$

-- Records a teacher's marks and feedback; the submission becomes Evaluated.
DROP PROCEDURE IF EXISTS USP_Tuition_EvaluateHomeworkSubmission $$
CREATE PROCEDURE USP_Tuition_EvaluateHomeworkSubmission(IN p_SubmissionId INT, IN p_Marks DECIMAL(6,2), IN p_Feedback LONGTEXT)
BEGIN
    UPDATE tuition_homework_submissions SET Marks = p_Marks, Feedback = p_Feedback, Status = 'Evaluated' WHERE Id = p_SubmissionId;
END $$

-- ------------------------------------------------------------- study materials ----

-- One page of active study materials, newest first. Filters (optional): a student's class; the class +
-- subject pairs a teacher teaches; a class; a subject. Result set 1: Total. Result set 2: the page.
DROP PROCEDURE IF EXISTS USP_Tuition_ListStudyMaterials $$
CREATE PROCEDURE USP_Tuition_ListStudyMaterials(
    IN p_VisibleToClassId INT, IN p_VisibleToTeacherId INT, IN p_ClassRoomId INT, IN p_SubjectId INT, IN p_Skip INT, IN p_Take INT)
BEGIN
    SELECT COUNT(*) AS Total
    FROM tuition_study_materials m
    WHERE m.IsActive = 1
      AND (p_VisibleToClassId IS NULL OR m.ClassRoomId = p_VisibleToClassId)
      AND (p_VisibleToTeacherId IS NULL OR EXISTS(SELECT 1 FROM tuition_teacher_assignments a
            WHERE a.TeacherUserId = p_VisibleToTeacherId AND a.ClassRoomId = m.ClassRoomId AND a.SubjectId = m.SubjectId))
      AND (p_ClassRoomId IS NULL OR m.ClassRoomId = p_ClassRoomId)
      AND (p_SubjectId IS NULL OR m.SubjectId = p_SubjectId);

    SELECT m.Id, m.ClassRoomId, c.Name, c.Section, m.SubjectId, s.Name AS Subject, m.Title, m.Description, m.ResourceType, m.ResourceUrl,
           m.CreatedAtUtc, m.UploadedByUserId
    FROM tuition_study_materials m
    JOIN tuition_classes c ON c.Id = m.ClassRoomId
    JOIN tuition_subjects s ON s.Id = m.SubjectId
    WHERE m.IsActive = 1
      AND (p_VisibleToClassId IS NULL OR m.ClassRoomId = p_VisibleToClassId)
      AND (p_VisibleToTeacherId IS NULL OR EXISTS(SELECT 1 FROM tuition_teacher_assignments a
            WHERE a.TeacherUserId = p_VisibleToTeacherId AND a.ClassRoomId = m.ClassRoomId AND a.SubjectId = m.SubjectId))
      AND (p_ClassRoomId IS NULL OR m.ClassRoomId = p_ClassRoomId)
      AND (p_SubjectId IS NULL OR m.SubjectId = p_SubjectId)
    ORDER BY m.CreatedAtUtc DESC
    LIMIT p_Skip, p_Take;
END $$

-- One active study material.
DROP PROCEDURE IF EXISTS USP_Tuition_GetActiveStudyMaterialById $$
CREATE PROCEDURE USP_Tuition_GetActiveStudyMaterialById(IN p_StudyMaterialId BIGINT)
BEGIN
    SELECT Id, ClassRoomId, SubjectId, UploadedByUserId, Title, Description, ResourceType, ResourceUrl, CreatedAtUtc, IsActive
    FROM tuition_study_materials
    WHERE Id = p_StudyMaterialId AND IsActive = 1;
END $$

-- Publishes a study material and returns its id in p_NewId.
DROP PROCEDURE IF EXISTS USP_Tuition_InsertStudyMaterial $$
CREATE PROCEDURE USP_Tuition_InsertStudyMaterial(
    IN p_ClassRoomId INT, IN p_SubjectId INT, IN p_UploadedByUserId INT, IN p_Title VARCHAR(160), IN p_Description VARCHAR(4000),
    IN p_ResourceType VARCHAR(40), IN p_ResourceUrl VARCHAR(1000), IN p_CreatedAtUtc DATETIME(6), OUT p_NewId BIGINT)
BEGIN
    INSERT INTO tuition_study_materials (ClassRoomId, SubjectId, UploadedByUserId, Title, Description, ResourceType, ResourceUrl, CreatedAtUtc, IsActive)
    VALUES (p_ClassRoomId, p_SubjectId, p_UploadedByUserId, p_Title, p_Description, p_ResourceType, p_ResourceUrl, p_CreatedAtUtc, 1);
    SET p_NewId = LAST_INSERT_ID();
END $$

-- Hides a study material.
DROP PROCEDURE IF EXISTS USP_Tuition_DeactivateStudyMaterial $$
CREATE PROCEDURE USP_Tuition_DeactivateStudyMaterial(IN p_StudyMaterialId BIGINT)
BEGIN
    UPDATE tuition_study_materials SET IsActive = 0 WHERE Id = p_StudyMaterialId;
END $$

-- ----------------------------------------------------------------- file access ----

-- Found = 1 when an uploaded file (URL ending in p_UrlSuffix) is visible to the student: active study
-- material or homework of their class, or their own homework submission.
DROP PROCEDURE IF EXISTS USP_Tuition_IsFileVisibleToStudent $$
CREATE PROCEDURE USP_Tuition_IsFileVisibleToStudent(IN p_StudentId INT, IN p_ClassRoomId INT, IN p_UrlSuffix LONGTEXT)
BEGIN
    SELECT (EXISTS(SELECT 1 FROM tuition_study_materials m
                   WHERE m.IsActive = 1 AND m.ClassRoomId = p_ClassRoomId AND RIGHT(m.ResourceUrl, CHAR_LENGTH(p_UrlSuffix)) = p_UrlSuffix)
         OR EXISTS(SELECT 1 FROM tuition_homework h
                   WHERE h.ClassRoomId = p_ClassRoomId AND h.AttachmentUrl IS NOT NULL AND RIGHT(h.AttachmentUrl, CHAR_LENGTH(p_UrlSuffix)) = p_UrlSuffix)
         OR EXISTS(SELECT 1 FROM tuition_homework_submissions s
                   WHERE s.StudentId = p_StudentId AND s.AttachmentUrl IS NOT NULL AND RIGHT(s.AttachmentUrl, CHAR_LENGTH(p_UrlSuffix)) = p_UrlSuffix)) AS Found;
END $$

-- Found = 1 when an uploaded file is visible to the teacher: active material or homework for a class +
-- subject they teach, or a submission to such homework.
DROP PROCEDURE IF EXISTS USP_Tuition_IsFileVisibleToTeacher $$
CREATE PROCEDURE USP_Tuition_IsFileVisibleToTeacher(IN p_TeacherUserId INT, IN p_UrlSuffix LONGTEXT)
BEGIN
    SELECT (EXISTS(SELECT 1 FROM tuition_study_materials m
                   JOIN tuition_teacher_assignments a ON a.TeacherUserId = p_TeacherUserId AND a.ClassRoomId = m.ClassRoomId AND a.SubjectId = m.SubjectId
                   WHERE m.IsActive = 1 AND RIGHT(m.ResourceUrl, CHAR_LENGTH(p_UrlSuffix)) = p_UrlSuffix)
         OR EXISTS(SELECT 1 FROM tuition_homework h
                   JOIN tuition_teacher_assignments a ON a.TeacherUserId = p_TeacherUserId AND a.ClassRoomId = h.ClassRoomId AND a.SubjectId = h.SubjectId
                   WHERE h.AttachmentUrl IS NOT NULL AND RIGHT(h.AttachmentUrl, CHAR_LENGTH(p_UrlSuffix)) = p_UrlSuffix)
         OR EXISTS(SELECT 1 FROM tuition_homework_submissions s
                   JOIN tuition_homework h ON h.Id = s.HomeworkId
                   JOIN tuition_teacher_assignments a ON a.TeacherUserId = p_TeacherUserId AND a.ClassRoomId = h.ClassRoomId AND a.SubjectId = h.SubjectId
                   WHERE s.AttachmentUrl IS NOT NULL AND RIGHT(s.AttachmentUrl, CHAR_LENGTH(p_UrlSuffix)) = p_UrlSuffix)) AS Found;
END $$

DELIMITER ;
