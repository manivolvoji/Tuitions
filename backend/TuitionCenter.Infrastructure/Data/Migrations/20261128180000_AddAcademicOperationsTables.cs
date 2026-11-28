using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TuitionManagement.API.Data.Migrations;

public partial class AddAcademicOperationsTables : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("ALTER TABLE `tuition_classes` ADD `CreatedDate` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6);");
        migrationBuilder.Sql("CREATE TABLE `tuition_class_subjects` (`Id` int NOT NULL AUTO_INCREMENT, `ClassRoomId` int NOT NULL, `SubjectId` int NOT NULL, PRIMARY KEY (`Id`), CONSTRAINT `FK_tuition_class_subjects_tuition_classes_ClassRoomId` FOREIGN KEY (`ClassRoomId`) REFERENCES `tuition_classes` (`Id`) ON DELETE CASCADE, CONSTRAINT `FK_tuition_class_subjects_tuition_subjects_SubjectId` FOREIGN KEY (`SubjectId`) REFERENCES `tuition_subjects` (`Id`) ON DELETE CASCADE) CHARACTER SET=utf8mb4;");
        migrationBuilder.Sql("CREATE UNIQUE INDEX `IX_tuition_class_subjects_ClassRoomId_SubjectId` ON `tuition_class_subjects` (`ClassRoomId`, `SubjectId`);");

        migrationBuilder.Sql("CREATE TABLE `tuition_fee_structures` (`Id` int NOT NULL AUTO_INCREMENT, `ClassRoomId` int NOT NULL, `Name` longtext NOT NULL, `Amount` decimal(10,2) NOT NULL, `Frequency` longtext NOT NULL, `DueDate` date NULL, `IsActive` tinyint(1) NOT NULL, `CreatedDate` datetime(6) NOT NULL, PRIMARY KEY (`Id`), CONSTRAINT `FK_tuition_fee_structures_tuition_classes_ClassRoomId` FOREIGN KEY (`ClassRoomId`) REFERENCES `tuition_classes` (`Id`) ON DELETE CASCADE) CHARACTER SET=utf8mb4;");
        migrationBuilder.Sql("CREATE INDEX `IX_tuition_fee_structures_ClassRoomId` ON `tuition_fee_structures` (`ClassRoomId`);");

        migrationBuilder.Sql("CREATE TABLE `tuition_exams` (`Id` int NOT NULL AUTO_INCREMENT, `ClassRoomId` int NOT NULL, `Name` longtext NOT NULL, `ExamDate` date NOT NULL, `IsPublished` tinyint(1) NOT NULL, `CreatedByUserId` int NOT NULL, `CreatedDate` datetime(6) NOT NULL, PRIMARY KEY (`Id`), CONSTRAINT `FK_tuition_exams_tuition_classes_ClassRoomId` FOREIGN KEY (`ClassRoomId`) REFERENCES `tuition_classes` (`Id`) ON DELETE CASCADE) CHARACTER SET=utf8mb4;");
        migrationBuilder.Sql("CREATE INDEX `IX_tuition_exams_ClassRoomId` ON `tuition_exams` (`ClassRoomId`);");
        migrationBuilder.Sql("CREATE TABLE `tuition_exam_subjects` (`Id` int NOT NULL AUTO_INCREMENT, `ExamId` int NOT NULL, `SubjectId` int NOT NULL, `MaximumMarks` decimal(8,2) NOT NULL, PRIMARY KEY (`Id`), CONSTRAINT `FK_tuition_exam_subjects_tuition_exams_ExamId` FOREIGN KEY (`ExamId`) REFERENCES `tuition_exams` (`Id`) ON DELETE CASCADE, CONSTRAINT `FK_tuition_exam_subjects_tuition_subjects_SubjectId` FOREIGN KEY (`SubjectId`) REFERENCES `tuition_subjects` (`Id`) ON DELETE RESTRICT) CHARACTER SET=utf8mb4;");
        migrationBuilder.Sql("CREATE UNIQUE INDEX `IX_tuition_exam_subjects_ExamId_SubjectId` ON `tuition_exam_subjects` (`ExamId`, `SubjectId`);");
        migrationBuilder.Sql("CREATE INDEX `IX_tuition_exam_subjects_SubjectId` ON `tuition_exam_subjects` (`SubjectId`);");
        migrationBuilder.Sql("CREATE TABLE `tuition_student_marks` (`Id` int NOT NULL AUTO_INCREMENT, `ExamId` int NOT NULL, `StudentId` int NOT NULL, `SubjectId` int NOT NULL, `Marks` decimal(8,2) NOT NULL, `Remarks` longtext NULL, PRIMARY KEY (`Id`), CONSTRAINT `FK_tuition_student_marks_tuition_exams_ExamId` FOREIGN KEY (`ExamId`) REFERENCES `tuition_exams` (`Id`) ON DELETE CASCADE, CONSTRAINT `FK_tuition_student_marks_tuition_students_StudentId` FOREIGN KEY (`StudentId`) REFERENCES `tuition_students` (`Id`) ON DELETE CASCADE, CONSTRAINT `FK_tuition_student_marks_tuition_subjects_SubjectId` FOREIGN KEY (`SubjectId`) REFERENCES `tuition_subjects` (`Id`) ON DELETE RESTRICT) CHARACTER SET=utf8mb4;");
        migrationBuilder.Sql("CREATE UNIQUE INDEX `IX_tuition_student_marks_ExamId_StudentId_SubjectId` ON `tuition_student_marks` (`ExamId`, `StudentId`, `SubjectId`);");
        migrationBuilder.Sql("CREATE INDEX `IX_tuition_student_marks_StudentId` ON `tuition_student_marks` (`StudentId`);");
        migrationBuilder.Sql("CREATE INDEX `IX_tuition_student_marks_SubjectId` ON `tuition_student_marks` (`SubjectId`);");

        migrationBuilder.Sql("CREATE TABLE `tuition_homework` (`Id` int NOT NULL AUTO_INCREMENT, `ClassRoomId` int NOT NULL, `SubjectId` int NOT NULL, `Title` longtext NOT NULL, `Description` longtext NOT NULL, `DueDate` date NOT NULL, `AttachmentUrl` longtext NULL, `CreatedByUserId` int NOT NULL, `CreatedDate` datetime(6) NOT NULL, PRIMARY KEY (`Id`), CONSTRAINT `FK_tuition_homework_tuition_classes_ClassRoomId` FOREIGN KEY (`ClassRoomId`) REFERENCES `tuition_classes` (`Id`) ON DELETE CASCADE, CONSTRAINT `FK_tuition_homework_tuition_subjects_SubjectId` FOREIGN KEY (`SubjectId`) REFERENCES `tuition_subjects` (`Id`) ON DELETE RESTRICT) CHARACTER SET=utf8mb4;");
        migrationBuilder.Sql("CREATE INDEX `IX_tuition_homework_ClassRoomId` ON `tuition_homework` (`ClassRoomId`);");
        migrationBuilder.Sql("CREATE INDEX `IX_tuition_homework_SubjectId` ON `tuition_homework` (`SubjectId`);");
        migrationBuilder.Sql("CREATE TABLE `tuition_homework_submissions` (`Id` int NOT NULL AUTO_INCREMENT, `HomeworkId` int NOT NULL, `StudentId` int NOT NULL, `SubmittedAt` datetime(6) NOT NULL, `AttachmentUrl` longtext NULL, `Remarks` longtext NULL, `Marks` decimal(6,2) NULL, `Feedback` longtext NULL, `Status` longtext NOT NULL, PRIMARY KEY (`Id`), CONSTRAINT `FK_tuition_homework_submissions_tuition_homework_HomeworkId` FOREIGN KEY (`HomeworkId`) REFERENCES `tuition_homework` (`Id`) ON DELETE CASCADE, CONSTRAINT `FK_tuition_homework_submissions_tuition_students_StudentId` FOREIGN KEY (`StudentId`) REFERENCES `tuition_students` (`Id`) ON DELETE CASCADE) CHARACTER SET=utf8mb4;");
        migrationBuilder.Sql("CREATE UNIQUE INDEX `IX_tuition_homework_submissions_HomeworkId_StudentId` ON `tuition_homework_submissions` (`HomeworkId`, `StudentId`);");
        migrationBuilder.Sql("CREATE INDEX `IX_tuition_homework_submissions_StudentId` ON `tuition_homework_submissions` (`StudentId`);");

        migrationBuilder.Sql("CREATE TABLE `tuition_timetable` (`Id` int NOT NULL AUTO_INCREMENT, `ClassRoomId` int NOT NULL, `SubjectId` int NOT NULL, `TeacherUserId` int NOT NULL, `DayOfWeek` int NOT NULL, `StartTime` time(6) NOT NULL, `EndTime` time(6) NOT NULL, `Room` longtext NULL, `PeriodNumber` int NOT NULL, PRIMARY KEY (`Id`), CONSTRAINT `FK_tuition_timetable_tuition_classes_ClassRoomId` FOREIGN KEY (`ClassRoomId`) REFERENCES `tuition_classes` (`Id`) ON DELETE CASCADE, CONSTRAINT `FK_tuition_timetable_tuition_subjects_SubjectId` FOREIGN KEY (`SubjectId`) REFERENCES `tuition_subjects` (`Id`) ON DELETE RESTRICT, CONSTRAINT `FK_tuition_timetable_tuition_users_TeacherUserId` FOREIGN KEY (`TeacherUserId`) REFERENCES `tuition_users` (`Id`) ON DELETE RESTRICT) CHARACTER SET=utf8mb4;");
        migrationBuilder.Sql("CREATE INDEX `IX_tuition_timetable_ClassRoomId` ON `tuition_timetable` (`ClassRoomId`);");
        migrationBuilder.Sql("CREATE INDEX `IX_tuition_timetable_SubjectId` ON `tuition_timetable` (`SubjectId`);");
        migrationBuilder.Sql("CREATE INDEX `IX_tuition_timetable_TeacherUserId` ON `tuition_timetable` (`TeacherUserId`);");

        migrationBuilder.Sql("CREATE TABLE `tuition_audit_logs` (`Id` bigint NOT NULL AUTO_INCREMENT, `UserId` int NULL, `Action` longtext NOT NULL, `Entity` longtext NOT NULL, `EntityId` longtext NULL, `CreatedDate` datetime(6) NOT NULL, `Details` longtext NULL, PRIMARY KEY (`Id`)) CHARACTER SET=utf8mb4;");
        migrationBuilder.Sql("CREATE INDEX `IX_tuition_audit_logs_UserId` ON `tuition_audit_logs` (`UserId`);");
        migrationBuilder.Sql("CREATE TABLE `tuition_enquiries` (`Id` int NOT NULL AUTO_INCREMENT, `ParentName` longtext NOT NULL, `Phone` longtext NOT NULL, `Email` longtext NULL, `ClassRoomId` int NULL, `Message` longtext NULL, `CreatedDate` datetime(6) NOT NULL, `Status` longtext NOT NULL, PRIMARY KEY (`Id`)) CHARACTER SET=utf8mb4;");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP TABLE IF EXISTS `tuition_enquiries`; DROP TABLE IF EXISTS `tuition_audit_logs`; DROP TABLE IF EXISTS `tuition_timetable`; DROP TABLE IF EXISTS `tuition_homework_submissions`; DROP TABLE IF EXISTS `tuition_homework`; DROP TABLE IF EXISTS `tuition_student_marks`; DROP TABLE IF EXISTS `tuition_exam_subjects`; DROP TABLE IF EXISTS `tuition_exams`; DROP TABLE IF EXISTS `tuition_fee_structures`; DROP TABLE IF EXISTS `tuition_class_subjects`;");
        migrationBuilder.Sql("ALTER TABLE `tuition_classes` DROP COLUMN `CreatedDate`;");
    }
}
