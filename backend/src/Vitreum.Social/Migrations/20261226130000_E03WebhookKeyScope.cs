using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Vitreum.Social.Migrations;

[DbContext(typeof(VitreumSocialDbContext))]
[Migration("20261226130000_E03WebhookKeyScope")]
internal sealed class E03WebhookKeyScope : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE "VitreumSocialInboundEvents"
                ADD COLUMN "ApiKeyId" uuid;

            UPDATE "VitreumSocialInboundEvents"
            SET "ApiKeyId" = '0193a420-0001-7000-8000-000000000001'
            WHERE "ApiKeyId" IS NULL;

            ALTER TABLE "VitreumSocialInboundEvents"
                ALTER COLUMN "ApiKeyId" SET NOT NULL,
                ADD CONSTRAINT "FK_VitreumSocialInboundEvents_ProviderApiKeys_ApiKeyId"
                    FOREIGN KEY ("ApiKeyId") REFERENCES "VitreumProviderApiKeys" ("Id") ON DELETE RESTRICT;

            DROP INDEX IF EXISTS "IX_VitreumSocialInboundEvents_Provider_ProviderEventId";
            CREATE UNIQUE INDEX "IX_VitreumSocialInboundEvents_Provider_ApiKey_EventId"
                ON "VitreumSocialInboundEvents" ("Provider", "ApiKeyId", "ProviderEventId");
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP INDEX IF EXISTS "IX_VitreumSocialInboundEvents_Provider_ApiKey_EventId";
            CREATE UNIQUE INDEX "IX_VitreumSocialInboundEvents_Provider_ProviderEventId"
                ON "VitreumSocialInboundEvents" ("Provider", "ProviderEventId");
            ALTER TABLE "VitreumSocialInboundEvents"
                DROP CONSTRAINT IF EXISTS "FK_VitreumSocialInboundEvents_ProviderApiKeys_ApiKeyId",
                DROP COLUMN IF EXISTS "ApiKeyId";
            """);
    }
}
