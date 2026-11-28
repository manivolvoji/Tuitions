using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TuitionManagement.API.Data.Migrations;

public partial class AddNormalizedRoles : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("CREATE TABLE `tuition_roles` (`Name` varchar(40) NOT NULL, `Description` varchar(160) NOT NULL, CONSTRAINT `PK_tuition_roles` PRIMARY KEY (`Name`)) CHARACTER SET=utf8mb4;");
        migrationBuilder.Sql("INSERT INTO `tuition_roles` (`Name`, `Description`) VALUES ('Admin', 'Center administrators'), ('Teacher', 'Teaching staff'), ('Student', 'Enrolled students');");
        migrationBuilder.Sql("ALTER TABLE `tuition_users` MODIFY COLUMN `Role` varchar(40) NOT NULL;");
        migrationBuilder.Sql("ALTER TABLE `tuition_users` ADD CONSTRAINT `FK_tuition_users_tuition_roles_Role` FOREIGN KEY (`Role`) REFERENCES `tuition_roles` (`Name`) ON DELETE RESTRICT;");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("ALTER TABLE `tuition_users` DROP FOREIGN KEY `FK_tuition_users_tuition_roles_Role`;");
        migrationBuilder.Sql("ALTER TABLE `tuition_users` MODIFY COLUMN `Role` longtext NOT NULL;");
        migrationBuilder.Sql("DROP TABLE `tuition_roles`;");
    }
}
