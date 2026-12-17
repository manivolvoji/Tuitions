-- =====================================================================================
-- Notifications module: the in-app bell. One row per recipient.
-- Table: tuition_notifications
-- =====================================================================================
DELIMITER $$

-- Sends the same notification to many users. p_UserIds is a JSON array of user ids, e.g. [4,7,9];
-- one row is inserted per entry, in order.
DROP PROCEDURE IF EXISTS USP_Tuition_InsertNotifications $$
CREATE PROCEDURE USP_Tuition_InsertNotifications(
    IN p_UserIds JSON, IN p_Type VARCHAR(40), IN p_Title VARCHAR(160), IN p_Message VARCHAR(2000), IN p_Link VARCHAR(500),
    IN p_CreatedAtUtc DATETIME(6))
BEGIN
    INSERT INTO tuition_notifications (RecipientUserId, Type, Title, Message, Link, CreatedAtUtc)
    SELECT j.UserId, p_Type, p_Title, p_Message, p_Link, p_CreatedAtUtc
    FROM JSON_TABLE(p_UserIds, '$[*]' COLUMNS (Seq FOR ORDINALITY, UserId INT PATH '$')) j
    ORDER BY j.Seq;
END $$

-- One page of a user's notifications, newest first. p_UnreadOnly = 1 lists unread ones only.
-- Result set 1: Total. Result set 2: the page.
DROP PROCEDURE IF EXISTS USP_Tuition_ListNotifications $$
CREATE PROCEDURE USP_Tuition_ListNotifications(IN p_UserId INT, IN p_UnreadOnly TINYINT, IN p_Skip INT, IN p_Take INT)
BEGIN
    SELECT COUNT(*) AS Total
    FROM tuition_notifications
    WHERE RecipientUserId = p_UserId AND (p_UnreadOnly = 0 OR ReadAtUtc IS NULL);

    SELECT Id, Type, Title, Message, Link, CreatedAtUtc, ReadAtUtc, (ReadAtUtc IS NOT NULL) AS IsRead
    FROM tuition_notifications
    WHERE RecipientUserId = p_UserId AND (p_UnreadOnly = 0 OR ReadAtUtc IS NULL)
    ORDER BY CreatedAtUtc DESC
    LIMIT p_Skip, p_Take;
END $$

-- Number of a user's unread notifications.
DROP PROCEDURE IF EXISTS USP_Tuition_CountUnreadNotifications $$
CREATE PROCEDURE USP_Tuition_CountUnreadNotifications(IN p_UserId INT)
BEGIN
    SELECT COUNT(*) AS Total FROM tuition_notifications WHERE RecipientUserId = p_UserId AND ReadAtUtc IS NULL;
END $$

-- One notification, only when it belongs to the user.
DROP PROCEDURE IF EXISTS USP_Tuition_GetNotification $$
CREATE PROCEDURE USP_Tuition_GetNotification(IN p_NotificationId BIGINT, IN p_UserId INT)
BEGIN
    SELECT Id, RecipientUserId, Type, Title, Message, Link, CreatedAtUtc, ReadAtUtc
    FROM tuition_notifications
    WHERE Id = p_NotificationId AND RecipientUserId = p_UserId;
END $$

-- Marks one notification read (an already-read one keeps its first read time).
DROP PROCEDURE IF EXISTS USP_Tuition_MarkNotificationRead $$
CREATE PROCEDURE USP_Tuition_MarkNotificationRead(IN p_NotificationId BIGINT, IN p_UserId INT, IN p_ReadAtUtc DATETIME(6))
BEGIN
    UPDATE tuition_notifications SET ReadAtUtc = p_ReadAtUtc
    WHERE Id = p_NotificationId AND RecipientUserId = p_UserId AND ReadAtUtc IS NULL;
END $$

-- Marks all of a user's unread notifications read. Affected = the number marked.
DROP PROCEDURE IF EXISTS USP_Tuition_MarkAllNotificationsRead $$
CREATE PROCEDURE USP_Tuition_MarkAllNotificationsRead(IN p_UserId INT, IN p_ReadAtUtc DATETIME(6))
BEGIN
    UPDATE tuition_notifications SET ReadAtUtc = p_ReadAtUtc WHERE RecipientUserId = p_UserId AND ReadAtUtc IS NULL;
    SELECT ROW_COUNT() AS Affected;
END $$

DELIMITER ;
