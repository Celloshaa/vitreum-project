using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Vitreum.Social.Migrations;

[DbContext(typeof(VitreumSocialDbContext))]
[Migration("20261204174500_InitialSocial")]
internal sealed class InitialSocial : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "VitreumInstagramAccounts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                ProviderProfileId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ProviderAccountId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                PlatformUserId = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Connected = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VitreumInstagramAccounts", account => account.Id);
            });

        migrationBuilder.CreateTable(
            name: "VitreumInstagramConnectAttempts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                ProviderProfileId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ExpectedProviderAccountId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                ExpectedPlatformUserId = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VitreumInstagramConnectAttempts", attempt => attempt.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_VitreumInstagramAccounts_ProviderAccountId",
            table: "VitreumInstagramAccounts",
            column: "ProviderAccountId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_VitreumInstagramAccounts_PlatformUserId",
            table: "VitreumInstagramAccounts",
            column: "PlatformUserId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_VitreumInstagramAccounts_TenantId",
            table: "VitreumInstagramAccounts",
            column: "TenantId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_VitreumInstagramConnectAttempts_TenantId",
            table: "VitreumInstagramConnectAttempts",
            column: "TenantId",
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "VitreumInstagramAccounts");
        migrationBuilder.DropTable(name: "VitreumInstagramConnectAttempts");
    }
}
