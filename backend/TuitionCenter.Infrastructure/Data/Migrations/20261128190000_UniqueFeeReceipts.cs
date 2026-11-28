using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TuitionManagement.API.Data.Migrations;

public partial class UniqueFeeReceipts : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("ALTER TABLE `tuition_fee_payments` MODIFY COLUMN `ReceiptNumber` varchar(64) NOT NULL;");
        migrationBuilder.Sql("CREATE UNIQUE INDEX `IX_tuition_fee_payments_ReceiptNumber` ON `tuition_fee_payments` (`ReceiptNumber`);");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP INDEX `IX_tuition_fee_payments_ReceiptNumber` ON `tuition_fee_payments`;");
        migrationBuilder.Sql("ALTER TABLE `tuition_fee_payments` MODIFY COLUMN `ReceiptNumber` longtext NOT NULL;");
    }
}
