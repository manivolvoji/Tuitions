-- =====================================================================================
-- People module: user accounts, students, teachers and teacher assignments.
-- Tables: tuition_users, tuition_students, tuition_classes, tuition_subjects,
--         tuition_teacher_assignments
-- =====================================================================================
DELIMITER $$

-- ---------------------------------------------------------------- user accounts ----

-- Returns Found = 1 when another account already uses this e-mail (case-insensitive).
-- p_ExceptUserId: the account being edited, which may keep its own e-mail (NULL when creating).
DROP PROCEDURE IF EXISTS USP_Tuition_UserEmailExists $$
CREATE PROCEDURE USP_Tuition_UserEmailExists(IN p_Email VARCHAR(255), IN p_ExceptUserId INT)
BEGIN
    SELECT EXISTS(
        SELECT 1 FROM tuition_users
        WHERE LOWER(Email) = p_Email AND (p_ExceptUserId IS NULL OR Id <> p_ExceptUserId)
    ) AS Found;
END $$

-- Inserts a login account and returns its new id in p_NewId.
DROP PROCEDURE IF EXISTS USP_Tuition_InsertUser $$
CREATE PROCEDURE USP_Tuition_InsertUser(
    IN p_Email VARCHAR(255), IN p_PasswordHash LONGTEXT, IN p_FirstName LONGTEXT, IN p_LastName LONGTEXT, IN p_Role VARCHAR(40),
    IN p_Phone LONGTEXT, IN p_Gender LONGTEXT, IN p_DateOfBirth DATE, IN p_Address LONGTEXT, IN p_Qualification LONGTEXT,
    IN p_Specialization LONGTEXT, IN p_JoiningDate DATE, IN p_CreatedDate DATETIME(6), OUT p_NewId INT)
BEGIN
    INSERT INTO tuition_users (Email, PasswordHash, FirstName, LastName, Role, IsActive, CreatedDate, Phone, Gender, DateOfBirth,
                               Address, Qualification, Specialization, JoiningDate)
    VALUES (p_Email, p_PasswordHash, p_FirstName, p_LastName, p_Role, 1, p_CreatedDate, p_Phone, p_Gender, p_DateOfBirth,
            p_Address, p_Qualification, p_Specialization, p_JoiningDate);
    SET p_NewId = LAST_INSERT_ID();
END $$

-- Returns id and role for each account in a comma-separated id list.
DROP PROCEDURE IF EXISTS USP_Tuition_ListUserRoles $$
CREATE PROCEDURE USP_Tuition_ListUserRoles(IN p_UserIds LONGTEXT)
BEGIN
    SELECT Id, Role FROM tuition_users WHERE FIND_IN_SET(Id, p_UserIds) ORDER BY Id;
END $$

-- Returns the ids of every active student and teacher account (announcement recipients).
DROP PROCEDURE IF EXISTS USP_Tuition_ListActiveStudentAndTeacherIds $$
CREATE PROCEDURE USP_Tuition_ListActiveStudentAndTeacherIds()
BEGIN
    SELECT Id FROM tuition_users WHERE IsActive = 1 AND Role IN ('Student', 'Teacher') ORDER BY Id;
END $$

-- -------------------------------------------------------------------- students ----

-- One page of active students. Filters (all optional): a search on first name, last name or
-- admission number; a class; or only classes a teacher is assigned to.
-- Result set 1: Total. Result set 2: the page, ordered by first name then last name.
DROP PROCEDURE IF EXISTS USP_Tuition_SearchActiveStudents $$
CREATE PROCEDURE USP_Tuition_SearchActiveStudents(
    IN p_Search VARCHAR(200), IN p_ClassRoomId INT, IN p_TeacherUserId INT, IN p_Skip INT, IN p_Take INT)
BEGIN
    SELECT COUNT(*) AS Total
    FROM tuition_students s
    JOIN tuition_users u ON u.Id = s.UserId
    WHERE s.Status = 'Active'
      AND (p_TeacherUserId IS NULL OR s.ClassRoomId IN (SELECT a.ClassRoomId FROM tuition_teacher_assignments a WHERE a.TeacherUserId = p_TeacherUserId))
      AND (p_ClassRoomId IS NULL OR s.ClassRoomId = p_ClassRoomId)
      AND (p_Search IS NULL OR LOCATE(p_Search, u.FirstName) > 0 OR LOCATE(p_Search, u.LastName) > 0 OR LOCATE(p_Search, s.AdmissionNumber) > 0);

    SELECT s.Id, s.AdmissionNumber, s.ClassRoomId, u.FirstName, u.LastName, u.Email, c.Name AS ClassName, c.Section,
           s.ParentName, s.ParentPhone, s.Status
    FROM tuition_students s
    JOIN tuition_users u ON u.Id = s.UserId
    JOIN tuition_classes c ON c.Id = s.ClassRoomId
    WHERE s.Status = 'Active'
      AND (p_TeacherUserId IS NULL OR s.ClassRoomId IN (SELECT a.ClassRoomId FROM tuition_teacher_assignments a WHERE a.TeacherUserId = p_TeacherUserId))
      AND (p_ClassRoomId IS NULL OR s.ClassRoomId = p_ClassRoomId)
      AND (p_Search IS NULL OR LOCATE(p_Search, u.FirstName) > 0 OR LOCATE(p_Search, u.LastName) > 0 OR LOCATE(p_Search, s.AdmissionNumber) > 0)
    ORDER BY u.FirstName, u.LastName
    LIMIT p_Skip, p_Take;
END $$

-- Full details of one student (any status) with class and account fields.
DROP PROCEDURE IF EXISTS USP_Tuition_GetStudentById $$
CREATE PROCEDURE USP_Tuition_GetStudentById(IN p_StudentId INT)
BEGIN
    SELECT s.Id, s.AdmissionNumber, s.AdmissionDate, s.Status, s.ClassRoomId, c.Name AS ClassName, c.Section, c.AcademicYear,
           s.ParentName, s.ParentPhone, s.ParentEmail, s.ProfileImage,
           u.FirstName, u.LastName, u.Email, u.Phone, u.Address, u.Gender, u.DateOfBirth
    FROM tuition_students s
    JOIN tuition_users u ON u.Id = s.UserId
    JOIN tuition_classes c ON c.Id = s.ClassRoomId
    WHERE s.Id = p_StudentId;
END $$

-- The core student columns for one active student (used for checks before changes).
DROP PROCEDURE IF EXISTS USP_Tuition_GetActiveStudentById $$
CREATE PROCEDURE USP_Tuition_GetActiveStudentById(IN p_StudentId INT)
BEGIN
    SELECT Id, AdmissionNumber, UserId, ClassRoomId, AdmissionDate, Status
    FROM tuition_students
    WHERE Id = p_StudentId AND Status = 'Active';
END $$

-- The student record that belongs to a login account. p_ActiveOnly = 1 ignores inactive students.
DROP PROCEDURE IF EXISTS USP_Tuition_GetStudentByUserId $$
CREATE PROCEDURE USP_Tuition_GetStudentByUserId(IN p_UserId INT, IN p_ActiveOnly TINYINT)
BEGIN
    SELECT Id, AdmissionNumber, UserId, ClassRoomId, AdmissionDate, Status
    FROM tuition_students
    WHERE UserId = p_UserId AND (p_ActiveOnly = 0 OR Status = 'Active');
END $$

-- The signed-in student's own profile with class and account fields.
DROP PROCEDURE IF EXISTS USP_Tuition_GetStudentProfileByUserId $$
CREATE PROCEDURE USP_Tuition_GetStudentProfileByUserId(IN p_UserId INT)
BEGIN
    SELECT s.Id, s.AdmissionNumber, s.AdmissionDate, s.Status, s.ParentName, s.ParentPhone, s.ParentEmail, s.ProfileImage,
           c.Name AS ClassName, c.Section, c.AcademicYear,
           u.FirstName, u.LastName, u.Email, u.Phone, u.Address, u.Gender, u.DateOfBirth
    FROM tuition_students s
    JOIN tuition_users u ON u.Id = s.UserId
    JOIN tuition_classes c ON c.Id = s.ClassRoomId
    WHERE s.UserId = p_UserId;
END $$

-- Active students of one class. p_OrderByLastName = 1 sorts by last name, otherwise by first name.
DROP PROCEDURE IF EXISTS USP_Tuition_ListActiveStudentsInClass $$
CREATE PROCEDURE USP_Tuition_ListActiveStudentsInClass(IN p_ClassRoomId INT, IN p_OrderByLastName TINYINT)
BEGIN
    SELECT s.Id, s.UserId, s.AdmissionNumber, u.FirstName, u.LastName, u.Email, s.ClassRoomId, s.AdmissionDate
    FROM tuition_students s
    JOIN tuition_users u ON u.Id = s.UserId
    WHERE s.Status = 'Active' AND s.ClassRoomId = p_ClassRoomId
    ORDER BY CASE WHEN p_OrderByLastName = 1 THEN u.LastName ELSE u.FirstName END,
             CASE WHEN p_OrderByLastName = 1 THEN u.FirstName ELSE u.LastName END;
END $$

-- Counts active students: all, in one class, or in the classes a teacher is assigned to.
DROP PROCEDURE IF EXISTS USP_Tuition_CountActiveStudents $$
CREATE PROCEDURE USP_Tuition_CountActiveStudents(IN p_ClassRoomId INT, IN p_TeacherUserId INT)
BEGIN
    SELECT COUNT(*) AS Total
    FROM tuition_students s
    WHERE s.Status = 'Active'
      AND (p_ClassRoomId IS NULL OR s.ClassRoomId = p_ClassRoomId)
      AND (p_TeacherUserId IS NULL OR s.ClassRoomId IN (SELECT a.ClassRoomId FROM tuition_teacher_assignments a WHERE a.TeacherUserId = p_TeacherUserId));
END $$

-- Inserts a student record (its login account must exist) and returns the new id in p_NewId.
DROP PROCEDURE IF EXISTS USP_Tuition_InsertStudent $$
CREATE PROCEDURE USP_Tuition_InsertStudent(
    IN p_AdmissionNumber VARCHAR(255), IN p_UserId INT, IN p_ClassRoomId INT, IN p_AdmissionDate DATE,
    IN p_ParentName LONGTEXT, IN p_ParentPhone LONGTEXT, IN p_ParentEmail LONGTEXT, IN p_CreatedDate DATETIME(6), OUT p_NewId INT)
BEGIN
    INSERT INTO tuition_students (AdmissionNumber, UserId, ClassRoomId, AdmissionDate, ParentName, ParentPhone, ParentEmail, Status, CreatedDate)
    VALUES (p_AdmissionNumber, p_UserId, p_ClassRoomId, p_AdmissionDate, p_ParentName, p_ParentPhone, p_ParentEmail, 'Active', p_CreatedDate);
    SET p_NewId = LAST_INSERT_ID();
END $$

-- Admin edit of a student: account fields and student fields in one statement.
DROP PROCEDURE IF EXISTS USP_Tuition_UpdateStudent $$
CREATE PROCEDURE USP_Tuition_UpdateStudent(
    IN p_StudentId INT, IN p_FirstName LONGTEXT, IN p_LastName LONGTEXT, IN p_Email VARCHAR(255), IN p_Phone LONGTEXT,
    IN p_Address LONGTEXT, IN p_Gender LONGTEXT, IN p_DateOfBirth DATE, IN p_ClassRoomId INT,
    IN p_ParentName LONGTEXT, IN p_ParentPhone LONGTEXT, IN p_ParentEmail LONGTEXT, IN p_UpdatedDate DATETIME(6))
BEGIN
    UPDATE tuition_students s
    JOIN tuition_users u ON u.Id = s.UserId
    SET u.FirstName = p_FirstName, u.LastName = p_LastName, u.Email = p_Email, u.Phone = p_Phone, u.Address = p_Address,
        u.Gender = p_Gender, u.DateOfBirth = p_DateOfBirth, u.UpdatedDate = p_UpdatedDate,
        s.ClassRoomId = p_ClassRoomId, s.ParentName = p_ParentName, s.ParentPhone = p_ParentPhone, s.ParentEmail = p_ParentEmail,
        s.UpdatedDate = p_UpdatedDate
    WHERE s.Id = p_StudentId;
END $$

-- A student's own profile edit: contact and parent details only.
DROP PROCEDURE IF EXISTS USP_Tuition_UpdateStudentOwnProfile $$
CREATE PROCEDURE USP_Tuition_UpdateStudentOwnProfile(
    IN p_UserId INT, IN p_Phone LONGTEXT, IN p_Address LONGTEXT, IN p_Gender LONGTEXT, IN p_DateOfBirth DATE,
    IN p_ParentName LONGTEXT, IN p_ParentPhone LONGTEXT, IN p_ParentEmail LONGTEXT, IN p_UpdatedDate DATETIME(6))
BEGIN
    UPDATE tuition_students s
    JOIN tuition_users u ON u.Id = s.UserId
    SET u.Phone = p_Phone, u.Address = p_Address, u.Gender = p_Gender, u.DateOfBirth = p_DateOfBirth, u.UpdatedDate = p_UpdatedDate,
        s.ParentName = p_ParentName, s.ParentPhone = p_ParentPhone, s.ParentEmail = p_ParentEmail, s.UpdatedDate = p_UpdatedDate
    WHERE s.UserId = p_UserId AND u.Role = 'Student';
END $$

-- Deactivates a student and their login account (students are never deleted).
DROP PROCEDURE IF EXISTS USP_Tuition_DeactivateStudent $$
CREATE PROCEDURE USP_Tuition_DeactivateStudent(IN p_StudentId INT, IN p_UpdatedDate DATETIME(6))
BEGIN
    UPDATE tuition_students s
    JOIN tuition_users u ON u.Id = s.UserId
    SET s.Status = 'Inactive', s.UpdatedDate = p_UpdatedDate, u.IsActive = 0, u.UpdatedDate = p_UpdatedDate
    WHERE s.Id = p_StudentId;
END $$

-- -------------------------------------------------------------------- teachers ----

-- Every teacher account (active or not), ordered by last name then first name.
DROP PROCEDURE IF EXISTS USP_Tuition_ListTeachers $$
CREATE PROCEDURE USP_Tuition_ListTeachers()
BEGIN
    SELECT Id, FirstName, LastName, Email, EmployeeNumber, Phone, Gender, DateOfBirth, Address, Qualification, Specialization, JoiningDate, IsActive
    FROM tuition_users
    WHERE Role = 'Teacher'
    ORDER BY LastName, FirstName;
END $$

-- Active teachers' names, ordered by first name then last name (registers and summaries).
DROP PROCEDURE IF EXISTS USP_Tuition_ListActiveTeacherNames $$
CREATE PROCEDURE USP_Tuition_ListActiveTeacherNames()
BEGIN
    SELECT Id, FirstName, LastName, EmployeeNumber
    FROM tuition_users
    WHERE Role = 'Teacher' AND IsActive = 1
    ORDER BY FirstName, LastName;
END $$

-- One teacher account (active or not).
DROP PROCEDURE IF EXISTS USP_Tuition_GetTeacherById $$
CREATE PROCEDURE USP_Tuition_GetTeacherById(IN p_TeacherUserId INT)
BEGIN
    SELECT Id, Email, PasswordHash, FirstName, LastName, Role, IsActive, CreatedDate, EmployeeNumber, Phone,
           Gender, DateOfBirth, Address, Qualification, Specialization, JoiningDate, UpdatedDate
    FROM tuition_users
    WHERE Id = p_TeacherUserId AND Role = 'Teacher';
END $$

-- Number of active teachers (admin dashboard).
DROP PROCEDURE IF EXISTS USP_Tuition_CountActiveTeachers $$
CREATE PROCEDURE USP_Tuition_CountActiveTeachers()
BEGIN
    SELECT COUNT(*) AS Total FROM tuition_users WHERE Role = 'Teacher' AND IsActive = 1;
END $$

-- Saves a teacher's profile fields.
DROP PROCEDURE IF EXISTS USP_Tuition_UpdateTeacher $$
CREATE PROCEDURE USP_Tuition_UpdateTeacher(
    IN p_TeacherUserId INT, IN p_FirstName LONGTEXT, IN p_LastName LONGTEXT, IN p_Email VARCHAR(255), IN p_Phone LONGTEXT,
    IN p_Gender LONGTEXT, IN p_DateOfBirth DATE, IN p_Address LONGTEXT, IN p_Qualification LONGTEXT, IN p_Specialization LONGTEXT,
    IN p_JoiningDate DATE, IN p_UpdatedDate DATETIME(6))
BEGIN
    UPDATE tuition_users
    SET FirstName = p_FirstName, LastName = p_LastName, Email = p_Email, Phone = p_Phone, Gender = p_Gender, DateOfBirth = p_DateOfBirth,
        Address = p_Address, Qualification = p_Qualification, Specialization = p_Specialization, JoiningDate = p_JoiningDate,
        UpdatedDate = p_UpdatedDate
    WHERE Id = p_TeacherUserId AND Role = 'Teacher';
END $$

-- Activates or deactivates a teacher account.
DROP PROCEDURE IF EXISTS USP_Tuition_SetTeacherActive $$
CREATE PROCEDURE USP_Tuition_SetTeacherActive(IN p_TeacherUserId INT, IN p_IsActive TINYINT, IN p_UpdatedDate DATETIME(6))
BEGIN
    UPDATE tuition_users SET IsActive = p_IsActive, UpdatedDate = p_UpdatedDate
    WHERE Id = p_TeacherUserId AND Role = 'Teacher';
END $$

-- --------------------------------------------------------- teacher assignments ----

-- A teacher's class + subject assignments. Class-level assignments (no subject) are not listed.
DROP PROCEDURE IF EXISTS USP_Tuition_ListTeacherAssignments $$
CREATE PROCEDURE USP_Tuition_ListTeacherAssignments(IN p_TeacherUserId INT)
BEGIN
    SELECT a.Id, a.TeacherUserId, a.ClassRoomId, c.Name AS ClassName, c.Section, s.Id AS SubjectId, s.Name AS SubjectName
    FROM tuition_teacher_assignments a
    JOIN tuition_classes c ON c.Id = a.ClassRoomId
    JOIN tuition_subjects s ON s.Id = a.SubjectId
    WHERE a.TeacherUserId = p_TeacherUserId
    ORDER BY a.Id;
END $$

-- A teacher's assignments to active classes and active subjects (teacher portal "My classes").
DROP PROCEDURE IF EXISTS USP_Tuition_ListTeacherClasses $$
CREATE PROCEDURE USP_Tuition_ListTeacherClasses(IN p_TeacherUserId INT)
BEGIN
    SELECT a.Id, a.ClassRoomId, c.Name AS ClassName, c.Section, c.AcademicYear, s.Id AS SubjectId, s.Name AS Subject
    FROM tuition_teacher_assignments a
    JOIN tuition_classes c ON c.Id = a.ClassRoomId AND c.IsActive = 1
    JOIN tuition_subjects s ON s.Id = a.SubjectId AND s.IsActive = 1
    WHERE a.TeacherUserId = p_TeacherUserId
    ORDER BY a.Id;
END $$

-- Found = 1 when the teacher is assigned to the class; with p_SubjectId, to that class + subject.
DROP PROCEDURE IF EXISTS USP_Tuition_IsTeacherAssigned $$
CREATE PROCEDURE USP_Tuition_IsTeacherAssigned(IN p_TeacherUserId INT, IN p_ClassRoomId INT, IN p_SubjectId INT)
BEGIN
    SELECT EXISTS(
        SELECT 1 FROM tuition_teacher_assignments
        WHERE TeacherUserId = p_TeacherUserId AND ClassRoomId = p_ClassRoomId AND (p_SubjectId IS NULL OR SubjectId = p_SubjectId)
    ) AS Found;
END $$

-- Number of different classes a teacher is assigned to.
DROP PROCEDURE IF EXISTS USP_Tuition_CountTeacherClasses $$
CREATE PROCEDURE USP_Tuition_CountTeacherClasses(IN p_TeacherUserId INT)
BEGIN
    SELECT COUNT(DISTINCT ClassRoomId) AS Total FROM tuition_teacher_assignments WHERE TeacherUserId = p_TeacherUserId;
END $$

-- Ids of the teachers assigned to a class (may repeat when a teacher has several subjects).
DROP PROCEDURE IF EXISTS USP_Tuition_ListTeacherIdsForClass $$
CREATE PROCEDURE USP_Tuition_ListTeacherIdsForClass(IN p_ClassRoomId INT)
BEGIN
    SELECT TeacherUserId FROM tuition_teacher_assignments WHERE ClassRoomId = p_ClassRoomId ORDER BY Id;
END $$

-- Assigns a teacher to a class + subject and returns the new id in p_NewId.
DROP PROCEDURE IF EXISTS USP_Tuition_InsertTeacherAssignment $$
CREATE PROCEDURE USP_Tuition_InsertTeacherAssignment(IN p_TeacherUserId INT, IN p_ClassRoomId INT, IN p_SubjectId INT, OUT p_NewId INT)
BEGIN
    INSERT INTO tuition_teacher_assignments (TeacherUserId, ClassRoomId, SubjectId) VALUES (p_TeacherUserId, p_ClassRoomId, p_SubjectId);
    SET p_NewId = LAST_INSERT_ID();
END $$

-- Removes one of a teacher's assignments. Affected = 0 when it does not exist for that teacher.
DROP PROCEDURE IF EXISTS USP_Tuition_DeleteTeacherAssignment $$
CREATE PROCEDURE USP_Tuition_DeleteTeacherAssignment(IN p_AssignmentId INT, IN p_TeacherUserId INT)
BEGIN
    DELETE FROM tuition_teacher_assignments WHERE Id = p_AssignmentId AND TeacherUserId = p_TeacherUserId;
    SELECT ROW_COUNT() AS Affected;
END $$

DELIMITER ;
