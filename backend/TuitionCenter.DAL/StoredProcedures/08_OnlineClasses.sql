-- =====================================================================================
-- Online classes module: scheduled live classes (meeting links) and who joined them.
-- Tables: tuition_online_classes, tuition_online_class_attendance (unique OnlineClassId + StudentId)
-- =====================================================================================
DELIMITER $$

-- One page of online classes. A class is upcoming until its end time (start + duration).
-- Filters: p_StudentClassId (a student's class) or p_TeacherUserId (classes the teacher hosts or
-- teaches the class + subject of); optional p_ClassRoomId; p_Upcoming = 1 for upcoming, 0 for past.
-- Result set 1: Total. Result set 2: the page, upcoming by start time, past newest first.
DROP PROCEDURE IF EXISTS USP_Tuition_ListOnlineClasses $$
CREATE PROCEDURE USP_Tuition_ListOnlineClasses(
    IN p_StudentClassId INT, IN p_TeacherUserId INT, IN p_ClassRoomId INT, IN p_Upcoming TINYINT, IN p_NowUtc DATETIME(6), IN p_Skip INT, IN p_Take INT)
BEGIN
    SELECT COUNT(*) AS Total
    FROM tuition_online_classes o
    WHERE (p_StudentClassId IS NULL OR o.ClassRoomId = p_StudentClassId)
      AND (p_StudentClassId IS NOT NULL OR p_TeacherUserId IS NULL OR o.TeacherUserId = p_TeacherUserId
           OR EXISTS(SELECT 1 FROM tuition_teacher_assignments a
                     WHERE a.TeacherUserId = p_TeacherUserId AND a.ClassRoomId = o.ClassRoomId AND a.SubjectId = o.SubjectId))
      AND (p_ClassRoomId IS NULL OR o.ClassRoomId = p_ClassRoomId)
      AND ((p_Upcoming = 1 AND DATE_ADD(o.StartsAtUtc, INTERVAL o.DurationMinutes MINUTE) >= p_NowUtc)
        OR (p_Upcoming = 0 AND DATE_ADD(o.StartsAtUtc, INTERVAL o.DurationMinutes MINUTE) < p_NowUtc));

    SELECT o.Id, o.ClassRoomId, c.Name AS ClassName, c.Section, o.SubjectId, s.Name AS Subject, o.TeacherUserId,
           CONCAT(u.FirstName, ' ', u.LastName) AS TeacherName, o.Title, o.Description, o.Platform, o.MeetingUrl, o.MeetingId, o.Passcode,
           o.StartsAtUtc, o.DurationMinutes, o.Status, o.RecordingUrl
    FROM tuition_online_classes o
    JOIN tuition_classes c ON c.Id = o.ClassRoomId
    JOIN tuition_subjects s ON s.Id = o.SubjectId
    JOIN tuition_users u ON u.Id = o.TeacherUserId
    WHERE (p_StudentClassId IS NULL OR o.ClassRoomId = p_StudentClassId)
      AND (p_StudentClassId IS NOT NULL OR p_TeacherUserId IS NULL OR o.TeacherUserId = p_TeacherUserId
           OR EXISTS(SELECT 1 FROM tuition_teacher_assignments a
                     WHERE a.TeacherUserId = p_TeacherUserId AND a.ClassRoomId = o.ClassRoomId AND a.SubjectId = o.SubjectId))
      AND (p_ClassRoomId IS NULL OR o.ClassRoomId = p_ClassRoomId)
      AND ((p_Upcoming = 1 AND DATE_ADD(o.StartsAtUtc, INTERVAL o.DurationMinutes MINUTE) >= p_NowUtc)
        OR (p_Upcoming = 0 AND DATE_ADD(o.StartsAtUtc, INTERVAL o.DurationMinutes MINUTE) < p_NowUtc))
    ORDER BY CASE WHEN p_Upcoming = 1 THEN o.StartsAtUtc END ASC,
             CASE WHEN p_Upcoming = 0 THEN o.StartsAtUtc END DESC
    LIMIT p_Skip, p_Take;
END $$

-- One online class; with p_ClassRoomId only when it belongs to that class.
DROP PROCEDURE IF EXISTS USP_Tuition_GetOnlineClassById $$
CREATE PROCEDURE USP_Tuition_GetOnlineClassById(IN p_OnlineClassId BIGINT, IN p_ClassRoomId INT)
BEGIN
    SELECT Id, ClassRoomId, SubjectId, TeacherUserId, CreatedByUserId, Title, Description, Platform, MeetingUrl, MeetingId, Passcode,
           StartsAtUtc, DurationMinutes, Status, RecordingUrl, CreatedAtUtc, UpdatedAtUtc
    FROM tuition_online_classes
    WHERE Id = p_OnlineClassId AND (p_ClassRoomId IS NULL OR ClassRoomId = p_ClassRoomId);
END $$

-- Classes (not cancelled) for the same teacher or class that start strictly between two times,
-- excluding p_ExcludeId (the class being edited). Used for clash checks.
DROP PROCEDURE IF EXISTS USP_Tuition_ListNearbyOnlineClasses $$
CREATE PROCEDURE USP_Tuition_ListNearbyOnlineClasses(
    IN p_ExcludeId BIGINT, IN p_TeacherUserId INT, IN p_ClassRoomId INT, IN p_StartsAfterUtc DATETIME(6), IN p_StartsBeforeUtc DATETIME(6))
BEGIN
    SELECT TeacherUserId, StartsAtUtc, DurationMinutes, Title
    FROM tuition_online_classes
    WHERE Id <> p_ExcludeId AND Status <> 'Cancelled'
      AND (TeacherUserId = p_TeacherUserId OR ClassRoomId = p_ClassRoomId)
      AND StartsAtUtc < p_StartsBeforeUtc AND StartsAtUtc > p_StartsAfterUtc;
END $$

-- Schedules an online class and returns its id in p_NewId.
DROP PROCEDURE IF EXISTS USP_Tuition_InsertOnlineClass $$
CREATE PROCEDURE USP_Tuition_InsertOnlineClass(
    IN p_ClassRoomId INT, IN p_SubjectId INT, IN p_TeacherUserId INT, IN p_CreatedByUserId INT, IN p_Title VARCHAR(160), IN p_Description VARCHAR(2000),
    IN p_Platform VARCHAR(40), IN p_MeetingUrl VARCHAR(1000), IN p_MeetingId VARCHAR(100), IN p_Passcode VARCHAR(100), IN p_StartsAtUtc DATETIME(6),
    IN p_DurationMinutes INT, IN p_Status VARCHAR(20), IN p_RecordingUrl VARCHAR(1000), IN p_CreatedAtUtc DATETIME(6), OUT p_NewId BIGINT)
BEGIN
    INSERT INTO tuition_online_classes (ClassRoomId, SubjectId, TeacherUserId, CreatedByUserId, Title, Description, Platform, MeetingUrl, MeetingId,
                                        Passcode, StartsAtUtc, DurationMinutes, Status, RecordingUrl, CreatedAtUtc)
    VALUES (p_ClassRoomId, p_SubjectId, p_TeacherUserId, p_CreatedByUserId, p_Title, p_Description, p_Platform, p_MeetingUrl, p_MeetingId,
            p_Passcode, p_StartsAtUtc, p_DurationMinutes, p_Status, p_RecordingUrl, p_CreatedAtUtc);
    SET p_NewId = LAST_INSERT_ID();
END $$

-- Saves every editable field of an online class (also used to cancel it).
DROP PROCEDURE IF EXISTS USP_Tuition_UpdateOnlineClass $$
CREATE PROCEDURE USP_Tuition_UpdateOnlineClass(
    IN p_OnlineClassId BIGINT, IN p_ClassRoomId INT, IN p_SubjectId INT, IN p_TeacherUserId INT, IN p_Title VARCHAR(160), IN p_Description VARCHAR(2000),
    IN p_Platform VARCHAR(40), IN p_MeetingUrl VARCHAR(1000), IN p_MeetingId VARCHAR(100), IN p_Passcode VARCHAR(100), IN p_StartsAtUtc DATETIME(6),
    IN p_DurationMinutes INT, IN p_Status VARCHAR(20), IN p_RecordingUrl VARCHAR(1000), IN p_UpdatedAtUtc DATETIME(6))
BEGIN
    UPDATE tuition_online_classes
    SET ClassRoomId = p_ClassRoomId, SubjectId = p_SubjectId, TeacherUserId = p_TeacherUserId, Title = p_Title, Description = p_Description,
        Platform = p_Platform, MeetingUrl = p_MeetingUrl, MeetingId = p_MeetingId, Passcode = p_Passcode, StartsAtUtc = p_StartsAtUtc,
        DurationMinutes = p_DurationMinutes, Status = p_Status, RecordingUrl = p_RecordingUrl, UpdatedAtUtc = p_UpdatedAtUtc
    WHERE Id = p_OnlineClassId;
END $$

-- ------------------------------------------------------------------------ joins ----

-- Who joined which classes, for a comma-separated list of online class ids; optionally one student only.
DROP PROCEDURE IF EXISTS USP_Tuition_ListOnlineClassJoins $$
CREATE PROCEDURE USP_Tuition_ListOnlineClassJoins(IN p_OnlineClassIds LONGTEXT, IN p_StudentId INT)
BEGIN
    SELECT OnlineClassId, StudentId, JoinedAtUtc
    FROM tuition_online_class_attendance
    WHERE FIND_IN_SET(OnlineClassId, p_OnlineClassIds) AND (p_StudentId IS NULL OR StudentId = p_StudentId);
END $$

-- Records that a student joined. Fails with a duplicate-key error if they already joined.
DROP PROCEDURE IF EXISTS USP_Tuition_InsertOnlineClassJoin $$
CREATE PROCEDURE USP_Tuition_InsertOnlineClassJoin(IN p_OnlineClassId BIGINT, IN p_StudentId INT, IN p_JoinedAtUtc DATETIME(6))
BEGIN
    INSERT INTO tuition_online_class_attendance (OnlineClassId, StudentId, JoinedAtUtc) VALUES (p_OnlineClassId, p_StudentId, p_JoinedAtUtc);
END $$

DELIMITER ;
