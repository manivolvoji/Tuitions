using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TuitionManagement.API.Data.Migrations;

public partial class AddStudentFeeInvoices : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("CREATE TABLE `tuition_student_fees` (`Id` int NOT NULL AUTO_INCREMENT, `StudentId` int NOT NULL, `FeeStructureId` int NOT NULL, `InvoiceNumber` varchar(64) NOT NULL, `BillingPeriod` varchar(20) NOT NULL, `AmountDue` decimal(10,2) NOT NULL, `DueDate` date NOT NULL, `Status` varchar(20) NOT NULL, `CreatedAtUtc` datetime(6) NOT NULL, `Version` int NOT NULL DEFAULT 0, CONSTRAINT `PK_tuition_student_fees` PRIMARY KEY (`Id`), CONSTRAINT `FK_tuition_student_fees_tuition_students_StudentId` FOREIGN KEY (`StudentId`) REFERENCES `tuition_students` (`Id`) ON DELETE RESTRICT, CONSTRAINT `FK_tuition_student_fees_tuition_fee_structures_FeeStructureId` FOREIGN KEY (`FeeStructureId`) REFERENCES `tuition_fee_structures` (`Id`) ON DELETE RESTRICT) CHARACTER SET=utf8mb4;");
        migrationBuilder.Sql("CREATE UNIQUE INDEX `IX_tuition_student_fees_InvoiceNumber` ON `tuition_student_fees` (`InvoiceNumber`);");
        migrationBuilder.Sql("CREATE UNIQUE INDEX `IX_tuition_student_fees_StudentId_FeeStructureId_BillingPeriod` ON `tuition_student_fees` (`StudentId`, `FeeStructureId`, `BillingPeriod`);");
        migrationBuilder.Sql("ALTER TABLE `tuition_fee_payments` ADD COLUMN `StudentFeeId` int NULL;");
        migrationBuilder.Sql("CREATE INDEX `IX_tuition_fee_payments_StudentFeeId` ON `tuition_fee_payments` (`StudentFeeId`);");
        migrationBuilder.Sql("ALTER TABLE `tuition_fee_payments` ADD CONSTRAINT `FK_tuition_fee_payments_tuition_student_fees_StudentFeeId` FOREIGN KEY (`StudentFeeId`) REFERENCES `tuition_student_fees` (`Id`) ON DELETE RESTRICT;");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("ALTER TABLE `tuition_fee_payments` DROP FOREIGN KEY `FK_tuition_fee_payments_tuition_student_fees_StudentFeeId`;");
        migrationBuilder.Sql("DROP INDEX `IX_tuition_fee_payments_StudentFeeId` ON `tuition_fee_payments`;");
        migrationBuilder.Sql("ALTER TABLE `tuition_fee_payments` DROP COLUMN `StudentFeeId`;");
        migrationBuilder.Sql("DROP TABLE `tuition_student_fees`;");
    }
}
