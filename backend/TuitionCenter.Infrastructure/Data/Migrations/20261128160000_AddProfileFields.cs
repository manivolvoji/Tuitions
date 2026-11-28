using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TuitionManagement.API.Data.Migrations;

public partial class AddProfileFields : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name: "EmployeeNumber", table: "tuition_users", type: "varchar(255)", nullable: true);
        migrationBuilder.AddColumn<string>(name: "Phone", table: "tuition_users", type: "longtext", nullable: true);
        migrationBuilder.AddColumn<string>(name: "Gender", table: "tuition_users", type: "longtext", nullable: true);
        migrationBuilder.AddColumn<DateOnly>(name: "DateOfBirth", table: "tuition_users", type: "date", nullable: true);
        migrationBuilder.AddColumn<string>(name: "Address", table: "tuition_users", type: "longtext", nullable: true);
        migrationBuilder.AddColumn<string>(name: "Qualification", table: "tuition_users", type: "longtext", nullable: true);
        migrationBuilder.AddColumn<string>(name: "Specialization", table: "tuition_users", type: "longtext", nullable: true);
        migrationBuilder.AddColumn<DateOnly>(name: "JoiningDate", table: "tuition_users", type: "date", nullable: true);
        migrationBuilder.AddColumn<DateTime>(name: "UpdatedDate", table: "tuition_users", type: "datetime(6)", nullable: true);
        migrationBuilder.CreateIndex(name: "IX_tuition_users_EmployeeNumber", table: "tuition_users", column: "EmployeeNumber", unique: true);

        migrationBuilder.AddColumn<int>(name: "ClassTeacherId", table: "tuition_classes", type: "int", nullable: true);
        migrationBuilder.AddColumn<DateTime>(name: "UpdatedDate", table: "tuition_classes", type: "datetime(6)", nullable: true);

        migrationBuilder.AddColumn<string>(name: "ParentEmail", table: "tuition_students", type: "longtext", nullable: true);
        migrationBuilder.AddColumn<string>(name: "ProfileImage", table: "tuition_students", type: "longtext", nullable: true);
        migrationBuilder.AddColumn<DateTime>(name: "UpdatedDate", table: "tuition_students", type: "datetime(6)", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "IX_tuition_users_EmployeeNumber", table: "tuition_users");
        migrationBuilder.DropColumn(name: "EmployeeNumber", table: "tuition_users");
        migrationBuilder.DropColumn(name: "Phone", table: "tuition_users");
        migrationBuilder.DropColumn(name: "Gender", table: "tuition_users");
        migrationBuilder.DropColumn(name: "DateOfBirth", table: "tuition_users");
        migrationBuilder.DropColumn(name: "Address", table: "tuition_users");
        migrationBuilder.DropColumn(name: "Qualification", table: "tuition_users");
        migrationBuilder.DropColumn(name: "Specialization", table: "tuition_users");
        migrationBuilder.DropColumn(name: "JoiningDate", table: "tuition_users");
        migrationBuilder.DropColumn(name: "UpdatedDate", table: "tuition_users");
        migrationBuilder.DropColumn(name: "ClassTeacherId", table: "tuition_classes");
        migrationBuilder.DropColumn(name: "UpdatedDate", table: "tuition_classes");
        migrationBuilder.DropColumn(name: "ParentEmail", table: "tuition_students");
        migrationBuilder.DropColumn(name: "ProfileImage", table: "tuition_students");
        migrationBuilder.DropColumn(name: "UpdatedDate", table: "tuition_students");
    }
}
