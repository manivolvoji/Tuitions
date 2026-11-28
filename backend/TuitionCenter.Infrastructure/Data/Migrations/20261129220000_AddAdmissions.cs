using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TuitionManagement.API.Data.Migrations;

public partial class AddAdmissions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("CREATE TABLE `tuition_admissions` (`Id` int NOT NULL AUTO_INCREMENT, `EnquiryId` int NOT NULL, `StudentId` int NOT NULL, `ApprovedByUserId` int NOT NULL, `AdmissionNumber` varchar(64) NOT NULL, `Status` varchar(30) NOT NULL, `ApprovedAtUtc` datetime(6) NOT NULL, CONSTRAINT `PK_tuition_admissions` PRIMARY KEY (`Id`), CONSTRAINT `FK_tuition_admissions_tuition_enquiries_EnquiryId` FOREIGN KEY (`EnquiryId`) REFERENCES `tuition_enquiries` (`Id`) ON DELETE RESTRICT, CONSTRAINT `FK_tuition_admissions_tuition_students_StudentId` FOREIGN KEY (`StudentId`) REFERENCES `tuition_students` (`Id`) ON DELETE RESTRICT, CONSTRAINT `FK_tuition_admissions_tuition_users_ApprovedByUserId` FOREIGN KEY (`ApprovedByUserId`) REFERENCES `tuition_users` (`Id`) ON DELETE RESTRICT) CHARACTER SET=utf8mb4;");
        migrationBuilder.Sql("CREATE UNIQUE INDEX `IX_tuition_admissions_EnquiryId` ON `tuition_admissions` (`EnquiryId`);");
        migrationBuilder.Sql("CREATE UNIQUE INDEX `IX_tuition_admissions_AdmissionNumber` ON `tuition_admissions` (`AdmissionNumber`);");
    }

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("DROP TABLE `tuition_admissions`;");
}
