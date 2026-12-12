using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Vitreum.Social.Migrations;
[DbContext(typeof(VitreumSocialDbContext))]
[Migration("20261210120000_SocialOperatingPlane")]
internal sealed class SocialOperatingPlane : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE "VitreumSocialInboundEvents"
              ADD COLUMN "ProcessingState" text NOT NULL DEFAULT 'pending',
              ADD COLUMN "ProcessingAttempts" integer NOT NULL DEFAULT 0,
              ADD COLUMN "ProcessedAt" timestamptz NULL,
              ADD COLUMN "ProcessingErrorCode" text NULL,
              ADD COLUMN "Historical" boolean NOT NULL DEFAULT false,
              ADD COLUMN "Actionable" boolean NOT NULL DEFAULT false;
            CREATE INDEX "IX_SocialInbound_Pending" ON "VitreumSocialInboundEvents" ("ReceivedAt") WHERE "ProcessingState" = 'pending';
            CREATE TABLE "VitreumSocialOutboundCommands" (
              "Id" uuid PRIMARY KEY, "TenantId" uuid NOT NULL,
              "CommandIdentity" text NOT NULL, "Operation" text NOT NULL,
              "ProviderAccountId" text NOT NULL, "IdempotencyKey" text NOT NULL,
              "State" text NOT NULL, "ResourceId" text NULL, "Attempts" integer NOT NULL,
              "CreatedAt" timestamptz NOT NULL, "UpdatedAt" timestamptz NOT NULL);
            CREATE UNIQUE INDEX "IX_SocialOutbound_Identity" ON "VitreumSocialOutboundCommands" ("TenantId", "CommandIdentity");
            -- Existing persisted events predate historical classification: never action them.
            UPDATE "VitreumSocialInboundEvents" SET "Historical" = true;
            """);
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TABLE "VitreumSocialOutboundCommands";
            DROP INDEX "IX_SocialInbound_Pending";
            ALTER TABLE "VitreumSocialInboundEvents" DROP COLUMN "ProcessingState", DROP COLUMN "ProcessingAttempts",
            DROP COLUMN "ProcessedAt", DROP COLUMN "ProcessingErrorCode", DROP COLUMN "Historical", DROP COLUMN "Actionable";
            """);
    }
}
