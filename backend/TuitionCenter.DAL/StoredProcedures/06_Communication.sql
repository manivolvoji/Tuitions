-- =====================================================================================
-- Communication module: admission enquiries from the public website, approved admissions,
-- and announcements.
-- Tables: tuition_enquiries, tuition_admissions, tuition_announcements
-- =====================================================================================
DELIMITER $$

-- ------------------------------------------------------------------- enquiries ----

-- Saves a website enquiry (status New) and returns its id in p_NewId.
DROP PROCEDURE IF EXISTS USP_Tuition_InsertEnquiry $$
CREATE PROCEDURE USP_Tuition_InsertEnquiry(
    IN p_ParentName LONGTEXT, IN p_Phone LONGTEXT, IN p_Email LONGTEXT, IN p_ClassRoomId INT, IN p_Message LONGTEXT,
    IN p_Status LONGTEXT, IN p_CreatedDate DATETIME(6), OUT p_NewId INT)
BEGIN
    INSERT INTO tuition_enquiries (ParentName, Phone, Email, ClassRoomId, Message, Status, CreatedDate)
    VALUES (p_ParentName, p_Phone, p_Email, p_ClassRoomId, p_Message, p_Status, p_CreatedDate);
    SET p_NewId = LAST_INSERT_ID();
END $$

-- Every enquiry, newest first.
DROP PROCEDURE IF EXISTS USP_Tuition_ListEnquiries $$
CREATE PROCEDURE USP_Tuition_ListEnquiries()
BEGIN
    SELECT Id, ParentName, Phone, Email, ClassRoomId, Message, CreatedDate, Status
    FROM tuition_enquiries
    ORDER BY CreatedDate DESC;
END $$

-- One enquiry.
DROP PROCEDURE IF EXISTS USP_Tuition_GetEnquiryById $$
CREATE PROCEDURE USP_Tuition_GetEnquiryById(IN p_EnquiryId INT)
BEGIN
    SELECT Id, ParentName, Phone, Email, ClassRoomId, Message, CreatedDate, Status FROM tuition_enquiries WHERE Id = p_EnquiryId;
END $$

-- Sets an enquiry's status.
DROP PROCEDURE IF EXISTS USP_Tuition_UpdateEnquiryStatus $$
CREATE PROCEDURE USP_Tuition_UpdateEnquiryStatus(IN p_EnquiryId INT, IN p_Status LONGTEXT)
BEGIN
    UPDATE tuition_enquiries SET Status = p_Status WHERE Id = p_EnquiryId;
END $$

-- ------------------------------------------------------------------ admissions ----

-- Found = 1 when the enquiry already has an admission.
DROP PROCEDURE IF EXISTS USP_Tuition_EnquiryHasAdmission $$
CREATE PROCEDURE USP_Tuition_EnquiryHasAdmission(IN p_EnquiryId INT)
BEGIN
    SELECT EXISTS(SELECT 1 FROM tuition_admissions WHERE EnquiryId = p_EnquiryId) AS Found;
END $$

-- Records an approved admission and returns its id in p_NewId.
DROP PROCEDURE IF EXISTS USP_Tuition_InsertAdmission $$
CREATE PROCEDURE USP_Tuition_InsertAdmission(
    IN p_EnquiryId INT, IN p_StudentId INT, IN p_ApprovedByUserId INT, IN p_AdmissionNumber VARCHAR(64), IN p_Status VARCHAR(30),
    IN p_ApprovedAtUtc DATETIME(6), OUT p_NewId INT)
BEGIN
    INSERT INTO tuition_admissions (EnquiryId, StudentId, ApprovedByUserId, AdmissionNumber, Status, ApprovedAtUtc)
    VALUES (p_EnquiryId, p_StudentId, p_ApprovedByUserId, p_AdmissionNumber, p_Status, p_ApprovedAtUtc);
    SET p_NewId = LAST_INSERT_ID();
END $$

-- Admissions with the student's name and class, newest first.
DROP PROCEDURE IF EXISTS USP_Tuition_ListAdmissions $$
CREATE PROCEDURE USP_Tuition_ListAdmissions()
BEGIN
    SELECT a.Id, a.AdmissionNumber, a.Status, a.ApprovedAtUtc, s.Id AS StudentId, u.FirstName, u.LastName, u.Email, s.ClassRoomId
    FROM tuition_admissions a
    JOIN tuition_students s ON s.Id = a.StudentId
    JOIN tuition_users u ON u.Id = s.UserId
    ORDER BY a.ApprovedAtUtc DESC;
END $$

-- --------------------------------------------------------------- announcements ----

-- Announcements that have not expired, newest first. Filters (optional):
--  p_ForClass = 1: only centre-wide ones and those for class p_ClassRoomId;
--  p_TeacherUserId: only centre-wide ones and those for the teacher's classes.
DROP PROCEDURE IF EXISTS USP_Tuition_ListCurrentAnnouncements $$
CREATE PROCEDURE USP_Tuition_ListCurrentAnnouncements(IN p_NowUtc DATETIME(6), IN p_ForClass TINYINT, IN p_ClassRoomId INT, IN p_TeacherUserId INT)
BEGIN
    SELECT a.Id, a.Title, a.Message, a.ClassRoomId, a.CreatedDate, a.ExpiryDate
    FROM tuition_announcements a
    WHERE (a.ExpiryDate IS NULL OR a.ExpiryDate >= p_NowUtc)
      AND (p_ForClass = 0 OR a.ClassRoomId IS NULL OR a.ClassRoomId = p_ClassRoomId)
      AND (p_TeacherUserId IS NULL OR a.ClassRoomId IS NULL
           OR a.ClassRoomId IN (SELECT t.ClassRoomId FROM tuition_teacher_assignments t WHERE t.TeacherUserId = p_TeacherUserId))
    ORDER BY a.CreatedDate DESC;
END $$

-- Publishes an announcement and returns its id in p_NewId.
DROP PROCEDURE IF EXISTS USP_Tuition_InsertAnnouncement $$
CREATE PROCEDURE USP_Tuition_InsertAnnouncement(
    IN p_Title LONGTEXT, IN p_Message LONGTEXT, IN p_ClassRoomId INT, IN p_ExpiryDate DATETIME(6), IN p_CreatedByUserId INT,
    IN p_CreatedDate DATETIME(6), OUT p_NewId INT)
BEGIN
    INSERT INTO tuition_announcements (Title, Message, ClassRoomId, ExpiryDate, CreatedByUserId, CreatedDate)
    VALUES (p_Title, p_Message, p_ClassRoomId, p_ExpiryDate, p_CreatedByUserId, p_CreatedDate);
    SET p_NewId = LAST_INSERT_ID();
END $$

DELIMITER ;
