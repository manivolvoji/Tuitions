using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TuitionManagement.API.Data.Migrations;

public partial class AddAuthTokens : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("CREATE TABLE `tuition_refresh_tokens` (`Id` bigint NOT NULL AUTO_INCREMENT, `UserId` int NOT NULL, `TokenHash` varchar(64) NOT NULL, `FamilyId` char(36) NOT NULL, `CreatedAtUtc` datetime(6) NOT NULL, `ExpiresAtUtc` datetime(6) NOT NULL, `RevokedAtUtc` datetime(6) NULL, `ReplacedByTokenHash` varchar(64) NULL, `CreatedByIp` varchar(45) NULL, `Version` int NOT NULL, CONSTRAINT `PK_tuition_refresh_tokens` PRIMARY KEY (`Id`), CONSTRAINT `FK_tuition_refresh_tokens_tuition_users_UserId` FOREIGN KEY (`UserId`) REFERENCES `tuition_users` (`Id`) ON DELETE CASCADE) CHARACTER SET=utf8mb4;");
        migrationBuilder.Sql("CREATE UNIQUE INDEX `IX_tuition_refresh_tokens_TokenHash` ON `tuition_refresh_tokens` (`TokenHash`);");
        migrationBuilder.Sql("CREATE INDEX `IX_tuition_refresh_tokens_UserId_FamilyId` ON `tuition_refresh_tokens` (`UserId`, `FamilyId`);");
        migrationBuilder.Sql("CREATE TABLE `tuition_password_reset_tokens` (`Id` bigint NOT NULL AUTO_INCREMENT, `UserId` int NOT NULL, `TokenHash` varchar(64) NOT NULL, `CreatedAtUtc` datetime(6) NOT NULL, `ExpiresAtUtc` datetime(6) NOT NULL, `UsedAtUtc` datetime(6) NULL, CONSTRAINT `PK_tuition_password_reset_tokens` PRIMARY KEY (`Id`), CONSTRAINT `FK_tuition_password_reset_tokens_tuition_users_UserId` FOREIGN KEY (`UserId`) REFERENCES `tuition_users` (`Id`) ON DELETE CASCADE) CHARACTER SET=utf8mb4;");
        migrationBuilder.Sql("CREATE UNIQUE INDEX `IX_tuition_password_reset_tokens_TokenHash` ON `tuition_password_reset_tokens` (`TokenHash`);");
        migrationBuilder.Sql("CREATE INDEX `IX_tuition_password_reset_tokens_UserId_ExpiresAtUtc` ON `tuition_password_reset_tokens` (`UserId`, `ExpiresAtUtc`);");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP TABLE `tuition_password_reset_tokens`;");
        migrationBuilder.Sql("DROP TABLE `tuition_refresh_tokens`;");
    }
}
