using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TuitionManagement.API.Data.Migrations;

public partial class AddMaterialsNotifications : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("CREATE TABLE `tuition_notifications` (`Id` bigint NOT NULL AUTO_INCREMENT, `RecipientUserId` int NOT NULL, `Type` varchar(40) NOT NULL, `Title` varchar(160) NOT NULL, `Message` varchar(2000) NOT NULL, `Link` varchar(500) NULL, `CreatedAtUtc` datetime(6) NOT NULL, `ReadAtUtc` datetime(6) NULL, CONSTRAINT `PK_tuition_notifications` PRIMARY KEY (`Id`), CONSTRAINT `FK_tuition_notifications_tuition_users_RecipientUserId` FOREIGN KEY (`RecipientUserId`) REFERENCES `tuition_users` (`Id`) ON DELETE CASCADE) CHARACTER SET=utf8mb4;");
        migrationBuilder.Sql("CREATE INDEX `IX_tuition_notifications_RecipientUserId_ReadAtUtc_CreatedAtUtc` ON `tuition_notifications` (`RecipientUserId`, `ReadAtUtc`, `CreatedAtUtc`);");
        migrationBuilder.Sql("CREATE TABLE `tuition_study_materials` (`Id` bigint NOT NULL AUTO_INCREMENT, `ClassRoomId` int NOT NULL, `SubjectId` int NOT NULL, `UploadedByUserId` int NOT NULL, `Title` varchar(160) NOT NULL, `Description` varchar(4000) NOT NULL, `ResourceType` varchar(40) NOT NULL, `ResourceUrl` varchar(1000) NOT NULL, `CreatedAtUtc` datetime(6) NOT NULL, `IsActive` tinyint(1) NOT NULL, CONSTRAINT `PK_tuition_study_materials` PRIMARY KEY (`Id`), CONSTRAINT `FK_tuition_study_materials_tuition_classes_ClassRoomId` FOREIGN KEY (`ClassRoomId`) REFERENCES `tuition_classes` (`Id`) ON DELETE CASCADE, CONSTRAINT `FK_tuition_study_materials_tuition_subjects_SubjectId` FOREIGN KEY (`SubjectId`) REFERENCES `tuition_subjects` (`Id`) ON DELETE RESTRICT, CONSTRAINT `FK_tuition_study_materials_tuition_users_UploadedByUserId` FOREIGN KEY (`UploadedByUserId`) REFERENCES `tuition_users` (`Id`) ON DELETE RESTRICT) CHARACTER SET=utf8mb4;");
        migrationBuilder.Sql("CREATE INDEX `IX_tuition_study_materials_ClassRoomId_SubjectId_IsActive` ON `tuition_study_materials` (`ClassRoomId`, `SubjectId`, `IsActive`);");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP TABLE `tuition_study_materials`;");
        migrationBuilder.Sql("DROP TABLE `tuition_notifications`;");
    }
}
