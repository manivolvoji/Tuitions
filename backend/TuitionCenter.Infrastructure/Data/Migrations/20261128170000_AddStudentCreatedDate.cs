using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TuitionManagement.API.Data.Migrations;

public partial class AddStudentCreatedDate : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AddColumn<DateTime>(
            name: "CreatedDate",
            table: "tuition_students",
            type: "datetime(6)",
            nullable: false,
            defaultValueSql: "CURRENT_TIMESTAMP(6)");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn(name: "CreatedDate", table: "tuition_students");
}
