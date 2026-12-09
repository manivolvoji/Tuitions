using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TuitionManagement.API.Data.Migrations;

public partial class AddTeacherAttendance : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // MySQL cannot roll back DDL, so clear any table left by an earlier failed run of this migration.
        migrationBuilder.Sql("DROP TABLE IF EXISTS `tuition_teacher_attendance`;");
        migrationBuilder.Sql("CREATE TABLE `tuition_teacher_attendance` (`Id` bigint NOT NULL AUTO_INCREMENT, `TeacherUserId` int NOT NULL, `Date` date NOT NULL, `Status` varchar(20) NOT NULL, `CheckInAtUtc` datetime(6) NULL, `CheckOutAtUtc` datetime(6) NULL, `Remarks` varchar(300) NULL, `MarkedByUserId` int NULL, `UpdatedAtUtc` datetime(6) NOT NULL, CONSTRAINT `PK_tuition_teacher_attendance` PRIMARY KEY (`Id`), CONSTRAINT `FK_teacher_attendance_teacher` FOREIGN KEY (`TeacherUserId`) REFERENCES `tuition_users` (`Id`) ON DELETE CASCADE, CONSTRAINT `FK_teacher_attendance_marked_by` FOREIGN KEY (`MarkedByUserId`) REFERENCES `tuition_users` (`Id`) ON DELETE SET NULL) CHARACTER SET=utf8mb4;");
        migrationBuilder.Sql("CREATE UNIQUE INDEX `IX_teacher_attendance_TeacherUserId_Date` ON `tuition_teacher_attendance` (`TeacherUserId`, `Date`);");
        migrationBuilder.Sql("CREATE INDEX `IX_teacher_attendance_Date` ON `tuition_teacher_attendance` (`Date`);");
        migrationBuilder.Sql("CREATE INDEX `IX_teacher_attendance_MarkedByUserId` ON `tuition_teacher_attendance` (`MarkedByUserId`);");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP TABLE `tuition_teacher_attendance`;");
    }
}
