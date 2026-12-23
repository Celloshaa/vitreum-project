using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Vitreum.Admin.Migrations;

[DbContext(typeof(VitreumAdminDbContext))]
[Migration("20261223223000_LiveChannelAutomation")]
internal sealed class LiveChannelAutomation : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE "VitreumAdminConversations"
            ADD COLUMN "AccountBindingId" uuid NULL,
            ADD COLUMN "Channel" varchar(32) NOT NULL DEFAULT 'dm',
            ADD COLUMN "PlatformPostId" varchar(256) NULL,
            ADD COLUMN "PlatformCommentId" varchar(512) NULL,
            ADD COLUMN "AutomationBlockedAt" timestamptz NULL,
            ADD COLUMN "AutomationControlChangedAt" timestamptz NULL;

        DROP INDEX "IX_AdminConversation_ProviderIdentity";
        CREATE UNIQUE INDEX "IX_AdminConversation_ProviderIdentity"
            ON "VitreumAdminConversations" ("TenantId", "Channel", "ProviderConversationId");
        CREATE UNIQUE INDEX "IX_AdminConversation_CommentWork"
            ON "VitreumAdminConversations" ("TenantId", "PlatformPostId", "PlatformCommentId")
            WHERE "Channel" = 'public_comment';
        CREATE INDEX "IX_AdminConversation_AccountBinding"
            ON "VitreumAdminConversations" ("TenantId", "AccountBindingId");

        ALTER TABLE "VitreumAdminMessages"
            ADD COLUMN "Transcript" text NULL,
            ADD COLUMN "ReplyToProviderMessageId" varchar(256) NULL;

        CREATE TABLE "VitreumAdminMessageMedia" (
          "Id" uuid PRIMARY KEY,
          "TenantId" uuid NOT NULL,
          "ConversationId" uuid NOT NULL,
          "ProviderMessageId" varchar(256) NOT NULL,
          "Ordinal" integer NOT NULL,
          "ProviderAttachmentId" varchar(256) NULL,
          "Kind" varchar(16) NOT NULL,
          "ContentType" varchar(128) NULL,
          "Bytes" bytea NULL,
          "Transcription" text NULL,
          "UnavailableReason" varchar(128) NULL
        );
        CREATE UNIQUE INDEX "IX_AdminMessageMedia_Identity"
            ON "VitreumAdminMessageMedia" ("TenantId", "ConversationId", "ProviderMessageId", "Ordinal");
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP TABLE IF EXISTS "VitreumAdminMessageMedia";
        ALTER TABLE "VitreumAdminMessages"
            DROP COLUMN "Transcript",
            DROP COLUMN "ReplyToProviderMessageId";
        DROP INDEX IF EXISTS "IX_AdminConversation_AccountBinding";
        DROP INDEX IF EXISTS "IX_AdminConversation_CommentWork";
        DROP INDEX "IX_AdminConversation_ProviderIdentity";
        CREATE UNIQUE INDEX "IX_AdminConversation_ProviderIdentity"
            ON "VitreumAdminConversations" ("TenantId", "ProviderConversationId");
        ALTER TABLE "VitreumAdminConversations"
            DROP COLUMN "AutomationControlChangedAt",
            DROP COLUMN "AutomationBlockedAt",
            DROP COLUMN "PlatformCommentId",
            DROP COLUMN "PlatformPostId",
            DROP COLUMN "Channel",
            DROP COLUMN "AccountBindingId";
        """);
}
