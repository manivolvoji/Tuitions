-- =====================================================================================
-- Fees module: fee structures (what a class pays), invoices (one per student per billing
-- period) and payments.
-- Tables: tuition_fee_structures, tuition_student_fees, tuition_fee_payments
-- =====================================================================================
DELIMITER $$

-- -------------------------------------------------------------- fee structures ----

-- Active fee structures with class names, ordered by class name then fee name.
DROP PROCEDURE IF EXISTS USP_Tuition_ListActiveFeeStructures $$
CREATE PROCEDURE USP_Tuition_ListActiveFeeStructures()
BEGIN
    SELECT f.Id, f.ClassRoomId, c.Name AS ClassName, c.Section, f.Name, f.Amount, f.Frequency, f.DueDate, f.IsActive
    FROM tuition_fee_structures f
    JOIN tuition_classes c ON c.Id = f.ClassRoomId
    WHERE f.IsActive = 1
    ORDER BY c.Name, f.Name;
END $$

-- A class's active fees (student portal).
DROP PROCEDURE IF EXISTS USP_Tuition_ListClassFeeStructures $$
CREATE PROCEDURE USP_Tuition_ListClassFeeStructures(IN p_ClassRoomId INT)
BEGIN
    SELECT Name, Amount, Frequency, DueDate
    FROM tuition_fee_structures
    WHERE ClassRoomId = p_ClassRoomId AND IsActive = 1
    ORDER BY Id;
END $$

-- One active fee structure.
DROP PROCEDURE IF EXISTS USP_Tuition_GetActiveFeeStructureById $$
CREATE PROCEDURE USP_Tuition_GetActiveFeeStructureById(IN p_FeeStructureId INT)
BEGIN
    SELECT Id, ClassRoomId, Name, Amount, Frequency, DueDate, IsActive, CreatedDate
    FROM tuition_fee_structures
    WHERE Id = p_FeeStructureId AND IsActive = 1;
END $$

-- Creates an active fee structure and returns its id in p_NewId.
DROP PROCEDURE IF EXISTS USP_Tuition_InsertFeeStructure $$
CREATE PROCEDURE USP_Tuition_InsertFeeStructure(
    IN p_ClassRoomId INT, IN p_Name LONGTEXT, IN p_Amount DECIMAL(10,2), IN p_Frequency LONGTEXT, IN p_DueDate DATE,
    IN p_CreatedDate DATETIME(6), OUT p_NewId INT)
BEGIN
    INSERT INTO tuition_fee_structures (ClassRoomId, Name, Amount, Frequency, DueDate, IsActive, CreatedDate)
    VALUES (p_ClassRoomId, p_Name, p_Amount, p_Frequency, p_DueDate, 1, p_CreatedDate);
    SET p_NewId = LAST_INSERT_ID();
END $$

-- Saves a fee structure's class, name, amount, frequency and due date.
DROP PROCEDURE IF EXISTS USP_Tuition_UpdateFeeStructure $$
CREATE PROCEDURE USP_Tuition_UpdateFeeStructure(
    IN p_FeeStructureId INT, IN p_ClassRoomId INT, IN p_Name LONGTEXT, IN p_Amount DECIMAL(10,2), IN p_Frequency LONGTEXT, IN p_DueDate DATE)
BEGIN
    UPDATE tuition_fee_structures
    SET ClassRoomId = p_ClassRoomId, Name = p_Name, Amount = p_Amount, Frequency = p_Frequency, DueDate = p_DueDate
    WHERE Id = p_FeeStructureId;
END $$

-- Deactivates a fee structure.
DROP PROCEDURE IF EXISTS USP_Tuition_DeactivateFeeStructure $$
CREATE PROCEDURE USP_Tuition_DeactivateFeeStructure(IN p_FeeStructureId INT)
BEGIN
    UPDATE tuition_fee_structures SET IsActive = 0 WHERE Id = p_FeeStructureId;
END $$

-- -------------------------------------------------------------------- invoices ----

-- Ids of the students who already have an invoice for this fee and billing period.
DROP PROCEDURE IF EXISTS USP_Tuition_ListInvoicedStudentIds $$
CREATE PROCEDURE USP_Tuition_ListInvoicedStudentIds(IN p_FeeStructureId INT, IN p_BillingPeriod VARCHAR(20))
BEGIN
    SELECT StudentId FROM tuition_student_fees WHERE FeeStructureId = p_FeeStructureId AND BillingPeriod = p_BillingPeriod;
END $$

-- Raises one invoice.
DROP PROCEDURE IF EXISTS USP_Tuition_InsertInvoice $$
CREATE PROCEDURE USP_Tuition_InsertInvoice(
    IN p_StudentId INT, IN p_FeeStructureId INT, IN p_InvoiceNumber VARCHAR(64), IN p_BillingPeriod VARCHAR(20), IN p_AmountDue DECIMAL(10,2),
    IN p_DueDate DATE, IN p_Status VARCHAR(20), IN p_CreatedAtUtc DATETIME(6))
BEGIN
    INSERT INTO tuition_student_fees (StudentId, FeeStructureId, InvoiceNumber, BillingPeriod, AmountDue, DueDate, Status, CreatedAtUtc, Version)
    VALUES (p_StudentId, p_FeeStructureId, p_InvoiceNumber, p_BillingPeriod, p_AmountDue, p_DueDate, p_Status, p_CreatedAtUtc, 0);
END $$

-- Invoices (all, or one student's) with student and fee names, by due date then admission number.
DROP PROCEDURE IF EXISTS USP_Tuition_ListInvoices $$
CREATE PROCEDURE USP_Tuition_ListInvoices(IN p_StudentId INT)
BEGIN
    SELECT i.Id, i.StudentId, s.AdmissionNumber, CONCAT(u.FirstName, ' ', u.LastName) AS Student, i.InvoiceNumber, i.BillingPeriod,
           f.Name AS Fee, i.AmountDue, i.DueDate, i.Status
    FROM tuition_student_fees i
    JOIN tuition_students s ON s.Id = i.StudentId
    JOIN tuition_users u ON u.Id = s.UserId
    JOIN tuition_fee_structures f ON f.Id = i.FeeStructureId
    WHERE p_StudentId IS NULL OR i.StudentId = p_StudentId
    ORDER BY i.DueDate, s.AdmissionNumber;
END $$

-- One student's invoices with the amount paid on each (student portal), by due date.
DROP PROCEDURE IF EXISTS USP_Tuition_ListStudentInvoices $$
CREATE PROCEDURE USP_Tuition_ListStudentInvoices(IN p_StudentId INT)
BEGIN
    SELECT i.Id, i.InvoiceNumber, i.BillingPeriod, f.Name AS FeeName, i.AmountDue, i.DueDate, i.Status,
           (SELECT SUM(p.Amount) FROM tuition_fee_payments p WHERE p.StudentFeeId = i.Id) AS Paid
    FROM tuition_student_fees i
    JOIN tuition_fee_structures f ON f.Id = i.FeeStructureId
    WHERE i.StudentId = p_StudentId
    ORDER BY i.DueDate;
END $$

-- One invoice.
DROP PROCEDURE IF EXISTS USP_Tuition_GetInvoiceById $$
CREATE PROCEDURE USP_Tuition_GetInvoiceById(IN p_StudentFeeId INT)
BEGIN
    SELECT Id, StudentId, FeeStructureId, InvoiceNumber, BillingPeriod, AmountDue, DueDate, Status, CreatedAtUtc, Version
    FROM tuition_student_fees
    WHERE Id = p_StudentFeeId;
END $$

-- Sets an invoice's status, but only if nobody changed it since it was read (Version check).
-- Affected = 0 means another payment changed the invoice first.
DROP PROCEDURE IF EXISTS USP_Tuition_UpdateInvoiceStatus $$
CREATE PROCEDURE USP_Tuition_UpdateInvoiceStatus(IN p_StudentFeeId INT, IN p_Version INT, IN p_Status VARCHAR(20))
BEGIN
    UPDATE tuition_student_fees SET Status = p_Status, Version = Version + 1
    WHERE Id = p_StudentFeeId AND Version = p_Version;
    SELECT ROW_COUNT() AS Affected;
END $$

-- -------------------------------------------------------------------- payments ----

-- Total paid against each invoice (invoices with no payments are not listed).
DROP PROCEDURE IF EXISTS USP_Tuition_ListPaidTotalsByInvoice $$
CREATE PROCEDURE USP_Tuition_ListPaidTotalsByInvoice()
BEGIN
    SELECT StudentFeeId, SUM(Amount) AS Paid FROM tuition_fee_payments WHERE StudentFeeId IS NOT NULL GROUP BY StudentFeeId;
END $$

-- Sum of payments, filtered by any of: invoice, student, paid on or after a time. NULL when nothing matches.
DROP PROCEDURE IF EXISTS USP_Tuition_SumPayments $$
CREATE PROCEDURE USP_Tuition_SumPayments(IN p_StudentFeeId INT, IN p_StudentId INT, IN p_PaidFromUtc DATETIME(6))
BEGIN
    SELECT SUM(Amount) AS Total
    FROM tuition_fee_payments
    WHERE (p_StudentFeeId IS NULL OR StudentFeeId = p_StudentFeeId)
      AND (p_StudentId IS NULL OR StudentId = p_StudentId)
      AND (p_PaidFromUtc IS NULL OR PaidAt >= p_PaidFromUtc);
END $$

-- Payments (all, or one student's) with the student's name, newest first.
DROP PROCEDURE IF EXISTS USP_Tuition_ListPayments $$
CREATE PROCEDURE USP_Tuition_ListPayments(IN p_StudentId INT)
BEGIN
    SELECT p.Id, p.StudentId, CONCAT(u.FirstName, ' ', u.LastName) AS Student, p.Amount, p.Month, p.Method, p.ReceiptNumber, p.PaidAt, p.StudentFeeId
    FROM tuition_fee_payments p
    JOIN tuition_students s ON s.Id = p.StudentId
    JOIN tuition_users u ON u.Id = s.UserId
    WHERE p_StudentId IS NULL OR p.StudentId = p_StudentId
    ORDER BY p.PaidAt DESC;
END $$

-- Records a payment and returns its id in p_NewId.
DROP PROCEDURE IF EXISTS USP_Tuition_InsertPayment $$
CREATE PROCEDURE USP_Tuition_InsertPayment(
    IN p_StudentId INT, IN p_StudentFeeId INT, IN p_Amount DECIMAL(10,2), IN p_Month LONGTEXT, IN p_Method LONGTEXT,
    IN p_ReceiptNumber VARCHAR(64), IN p_PaidAt DATETIME(6), OUT p_NewId INT)
BEGIN
    INSERT INTO tuition_fee_payments (StudentId, StudentFeeId, Amount, Month, Method, ReceiptNumber, PaidAt)
    VALUES (p_StudentId, p_StudentFeeId, p_Amount, p_Month, p_Method, p_ReceiptNumber, p_PaidAt);
    SET p_NewId = LAST_INSERT_ID();
END $$

DELIMITER ;
