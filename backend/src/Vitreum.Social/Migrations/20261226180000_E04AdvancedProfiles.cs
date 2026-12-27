using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Vitreum.Social.Migrations;

[DbContext(typeof(VitreumSocialDbContext))]
[Migration("20261226180000_E04AdvancedProfiles")]
internal sealed class E04AdvancedProfiles : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE "VitreumInstagramAccounts"
                ADD COLUMN "Username" text;

            CREATE TABLE "VitreumAdvancedSettings" (
                "TenantId" uuid NOT NULL,
                "UserId" uuid NOT NULL,
                "Active" boolean NOT NULL,
                "SelectedProfileId" uuid,
                CONSTRAINT "PK_VitreumAdvancedSettings" PRIMARY KEY ("TenantId", "UserId")
            );

            CREATE TABLE "VitreumAdvancedProfiles" (
                "Id" uuid NOT NULL,
                "TenantId" uuid NOT NULL,
                "UserId" uuid NOT NULL,
                "VerifiedInstagramUserId" text NOT NULL,
                "Username" text,
                "ProfileReference" text NOT NULL,
                "CheckState" text NOT NULL,
                "CheckReason" text,
                "CheckedAt" timestamp with time zone,
                "CheckOccurredAt" timestamp with time zone,
                "CheckSourceId" text,
                CONSTRAINT "PK_VitreumAdvancedProfiles" PRIMARY KEY ("Id")
            );

            CREATE UNIQUE INDEX "IX_VitreumAdvancedProfiles_Identity"
                ON "VitreumAdvancedProfiles" ("TenantId", "UserId", "VerifiedInstagramUserId");
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TABLE IF EXISTS "VitreumAdvancedProfiles";
            DROP TABLE IF EXISTS "VitreumAdvancedSettings";
            ALTER TABLE "VitreumInstagramAccounts" DROP COLUMN IF EXISTS "Username";
            """);
    }
}
