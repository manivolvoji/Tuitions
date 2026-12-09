using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TuitionManagement.API.Data.Migrations;

public partial class AddOnlineClasses : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // MySQL cannot roll back DDL, so clear any tables left by an earlier failed run of this migration.
        migrationBuilder.Sql("DROP TABLE IF EXISTS `tuition_online_class_attendance`;");
        migrationBuilder.Sql("DROP TABLE IF EXISTS `tuition_online_classes`;");
        migrationBuilder.Sql("CREATE TABLE `tuition_online_classes` (`Id` bigint NOT NULL AUTO_INCREMENT, `ClassRoomId` int NOT NULL, `SubjectId` int NOT NULL, `TeacherUserId` int NOT NULL, `CreatedByUserId` int NOT NULL, `Title` varchar(160) NOT NULL, `Description` varchar(2000) NULL, `Platform` varchar(40) NOT NULL, `MeetingUrl` varchar(1000) NOT NULL, `MeetingId` varchar(100) NULL, `Passcode` varchar(100) NULL, `StartsAtUtc` datetime(6) NOT NULL, `DurationMinutes` int NOT NULL, `Status` varchar(20) NOT NULL, `RecordingUrl` varchar(1000) NULL, `CreatedAtUtc` datetime(6) NOT NULL, `UpdatedAtUtc` datetime(6) NULL, CONSTRAINT `PK_tuition_online_classes` PRIMARY KEY (`Id`), CONSTRAINT `FK_tuition_online_classes_tuition_classes_ClassRoomId` FOREIGN KEY (`ClassRoomId`) REFERENCES `tuition_classes` (`Id`) ON DELETE CASCADE, CONSTRAINT `FK_tuition_online_classes_tuition_subjects_SubjectId` FOREIGN KEY (`SubjectId`) REFERENCES `tuition_subjects` (`Id`) ON DELETE RESTRICT, CONSTRAINT `FK_tuition_online_classes_tuition_users_TeacherUserId` FOREIGN KEY (`TeacherUserId`) REFERENCES `tuition_users` (`Id`) ON DELETE RESTRICT, CONSTRAINT `FK_tuition_online_classes_tuition_users_CreatedByUserId` FOREIGN KEY (`CreatedByUserId`) REFERENCES `tuition_users` (`Id`) ON DELETE RESTRICT) CHARACTER SET=utf8mb4;");
        migrationBuilder.Sql("CREATE INDEX `IX_tuition_online_classes_ClassRoomId_StartsAtUtc` ON `tuition_online_classes` (`ClassRoomId`, `StartsAtUtc`);");
        migrationBuilder.Sql("CREATE INDEX `IX_tuition_online_classes_TeacherUserId_StartsAtUtc` ON `tuition_online_classes` (`TeacherUserId`, `StartsAtUtc`);");
        migrationBuilder.Sql("CREATE INDEX `IX_tuition_online_classes_SubjectId` ON `tuition_online_classes` (`SubjectId`);");
        migrationBuilder.Sql("CREATE INDEX `IX_tuition_online_classes_CreatedByUserId` ON `tuition_online_classes` (`CreatedByUserId`);");
        migrationBuilder.Sql("CREATE TABLE `tuition_online_class_attendance` (`Id` bigint NOT NULL AUTO_INCREMENT, `OnlineClassId` bigint NOT NULL, `StudentId` int NOT NULL, `JoinedAtUtc` datetime(6) NOT NULL, CONSTRAINT `PK_tuition_online_class_attendance` PRIMARY KEY (`Id`), CONSTRAINT `FK_online_class_attendance_online_class` FOREIGN KEY (`OnlineClassId`) REFERENCES `tuition_online_classes` (`Id`) ON DELETE CASCADE, CONSTRAINT `FK_online_class_attendance_student` FOREIGN KEY (`StudentId`) REFERENCES `tuition_students` (`Id`) ON DELETE CASCADE) CHARACTER SET=utf8mb4;");
        migrationBuilder.Sql("CREATE UNIQUE INDEX `IX_tuition_online_class_attendance_OnlineClassId_StudentId` ON `tuition_online_class_attendance` (`OnlineClassId`, `StudentId`);");
        migrationBuilder.Sql("CREATE INDEX `IX_tuition_online_class_attendance_StudentId` ON `tuition_online_class_attendance` (`StudentId`);");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP TABLE `tuition_online_class_attendance`;");
        migrationBuilder.Sql("DROP TABLE `tuition_online_classes`;");
    }
}
