using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Vitreum.Social.Migrations;

[DbContext(typeof(VitreumSocialDbContext))]
[Migration("20261213160000_SocialIngressReceipt")]
internal sealed class SocialIngressReceipt : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE "VitreumSocialInboundEvents"
              ADD COLUMN "AccountBindingId" uuid,
              ALTER COLUMN "ProviderAccountId" DROP NOT NULL,
              ALTER COLUMN "TenantId" DROP NOT NULL,
              ADD COLUMN "CorrelationId" text,
              ADD COLUMN "ProcessingErrorStage" text,
              DROP COLUMN "ConversationId",
              DROP COLUMN "ProviderMessageId",
              DROP COLUMN "SenderId",
              DROP COLUMN "Text",
              DROP COLUMN "Actionable",
              ALTER COLUMN "PayloadJson" TYPE bytea USING convert_to("PayloadJson"::text, 'UTF8'),
              ALTER COLUMN "PayloadJson" DROP NOT NULL;
            ALTER TABLE "VitreumSocialInboundEvents" RENAME COLUMN "PayloadJson" TO "PayloadBody";
            UPDATE "VitreumSocialInboundEvents" AS receipt
               SET "AccountBindingId" = account."Id"
              FROM "VitreumInstagramAccounts" AS account
             WHERE receipt."TenantId" = account."TenantId"
               AND receipt."ProviderAccountId" = account."ProviderAccountId";
            UPDATE "VitreumSocialInboundEvents" SET "PayloadBody" = NULL
             WHERE "ProcessingState" = 'processed'
               AND "EventType" = 'social.message.received';
            CREATE INDEX "IX_SocialInbound_RetryDeadline"
              ON "VitreumSocialInboundEvents" ("NextAttemptAt")
              WHERE "ProcessingState" = 'pending' AND "NextAttemptAt" IS NOT NULL;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP INDEX "IX_SocialInbound_RetryDeadline";
            DELETE FROM "VitreumSocialInboundEvents" WHERE "TenantId" IS NULL OR "ProviderAccountId" IS NULL;
            UPDATE "VitreumSocialInboundEvents" SET "PayloadBody" = convert_to('{}', 'UTF8')
             WHERE "PayloadBody" IS NULL;
            ALTER TABLE "VitreumSocialInboundEvents" RENAME COLUMN "PayloadBody" TO "PayloadJson";
            ALTER TABLE "VitreumSocialInboundEvents"
              DROP COLUMN "AccountBindingId",
              ALTER COLUMN "ProviderAccountId" SET NOT NULL,
              ALTER COLUMN "TenantId" SET NOT NULL,
              DROP COLUMN "CorrelationId",
              DROP COLUMN "ProcessingErrorStage",
              ADD COLUMN "ConversationId" varchar(256),
              ADD COLUMN "ProviderMessageId" varchar(256),
              ADD COLUMN "SenderId" varchar(256),
              ADD COLUMN "Text" text,
              ADD COLUMN "Actionable" boolean NOT NULL DEFAULT false,
              ALTER COLUMN "PayloadJson" TYPE jsonb USING convert_from("PayloadJson", 'UTF8')::jsonb,
              ALTER COLUMN "PayloadJson" SET NOT NULL;
            """);
    }
}
