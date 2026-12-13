using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Vitreum.Admin.Migrations;

[DbContext(typeof(VitreumAdminDbContext))]
[Migration("20261213150000_InitialAdmin")]
internal sealed class InitialAdmin : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE EXTENSION IF NOT EXISTS vector;

            CREATE TABLE "VitreumAdminCustomers" (
              "Id" uuid PRIMARY KEY,
              "TenantId" uuid NOT NULL,
              "Provider" varchar(32) NOT NULL,
              "ProviderCustomerId" varchar(256) NOT NULL,
              "Username" varchar(256) NULL,
              "DisplayName" varchar(512) NULL,
              "LifecycleState" varchar(32) NOT NULL,
              "FirstSeenAt" timestamptz NOT NULL,
              "LastInteractionAt" timestamptz NOT NULL,
              "NextFollowUpAt" timestamptz NULL,
              "UpdatedAt" timestamptz NOT NULL
            );
            CREATE UNIQUE INDEX "IX_AdminCustomer_ProviderIdentity"
              ON "VitreumAdminCustomers" ("TenantId", "Provider", "ProviderCustomerId");
            CREATE INDEX "IX_VitreumAdminCustomers_TenantId_NextFollowUpAt"
              ON "VitreumAdminCustomers" ("TenantId", "NextFollowUpAt");

            CREATE TABLE "VitreumAdminConversations" (
              "Id" uuid PRIMARY KEY,
              "TenantId" uuid NOT NULL,
              "CustomerId" uuid NOT NULL,
              "ProviderConversationId" varchar(256) NOT NULL,
              "Revision" bigint NOT NULL,
              "Ownership" varchar(32) NOT NULL,
              "CreatedAt" timestamptz NOT NULL,
              "LastInboundAt" timestamptz NULL,
              "LastOutboundAt" timestamptz NULL,
              "PendingAiRevision" bigint NULL,
              "ProcessingAiRevision" bigint NULL,
              "AiLeaseUntil" timestamptz NULL,
              "NextAiAttemptAt" timestamptz NULL,
              "AiAttemptCount" integer NOT NULL,
              "UpdatedAt" timestamptz NOT NULL
            );
            CREATE UNIQUE INDEX "IX_AdminConversation_ProviderIdentity"
              ON "VitreumAdminConversations" ("TenantId", "ProviderConversationId");
            CREATE INDEX "IX_AdminConversation_AiQueue"
              ON "VitreumAdminConversations" ("PendingAiRevision", "NextAiAttemptAt", "AiLeaseUntil");
            CREATE INDEX "IX_VitreumAdminConversations_TenantId_CustomerId_UpdatedAt"
              ON "VitreumAdminConversations" ("TenantId", "CustomerId", "UpdatedAt");

            CREATE TABLE "VitreumAdminMessages" (
              "Id" uuid PRIMARY KEY,
              "TenantId" uuid NOT NULL,
              "ConversationId" uuid NOT NULL,
              "CustomerId" uuid NOT NULL,
              "ProviderMessageId" varchar(256) NULL,
              "ProviderEventId" varchar(256) NULL,
              "CommandIdentity" varchar(256) NULL,
              "ConversationRevision" bigint NOT NULL,
              "Direction" varchar(16) NOT NULL,
              "Actor" varchar(32) NOT NULL,
              "Text" text NOT NULL,
              "OccurredAt" timestamptz NOT NULL,
              "Source" varchar(32) NOT NULL
            );
            CREATE UNIQUE INDEX "IX_AdminMessage_ProviderMessage"
              ON "VitreumAdminMessages" ("TenantId", "ProviderMessageId");
            CREATE UNIQUE INDEX "IX_AdminMessage_CommandIdentity"
              ON "VitreumAdminMessages" ("TenantId", "CommandIdentity");
            CREATE INDEX "IX_VitreumAdminMessages_TenantId_ConversationId_ConversationRevision"
              ON "VitreumAdminMessages" ("TenantId", "ConversationId", "ConversationRevision");
            CREATE INDEX "IX_VitreumAdminMessages_TenantId_ConversationId_OccurredAt"
              ON "VitreumAdminMessages" ("TenantId", "ConversationId", "OccurredAt");
            CREATE INDEX "IX_VitreumAdminMessages_TenantId_CustomerId_OccurredAt"
              ON "VitreumAdminMessages" ("TenantId", "CustomerId", "OccurredAt");

            CREATE TABLE "VitreumAdminRelationshipFacts" (
              "Id" uuid PRIMARY KEY,
              "TenantId" uuid NOT NULL,
              "CustomerId" uuid NOT NULL,
              "FactKey" varchar(256) NOT NULL,
              "FactValue" text NOT NULL,
              "Source" varchar(64) NOT NULL,
              "Confidence" double precision NOT NULL,
              "Version" integer NOT NULL,
              "Status" varchar(32) NOT NULL,
              "EffectiveAt" timestamptz NOT NULL,
              "SupersededAt" timestamptz NULL,
              "CreatedAt" timestamptz NOT NULL
            );
            CREATE UNIQUE INDEX "IX_RelationshipFact_Version"
              ON "VitreumAdminRelationshipFacts" ("TenantId", "CustomerId", "FactKey", "Version");
            CREATE INDEX "IX_VitreumAdminRelationshipFacts_TenantId_CustomerId_FactKey_Status"
              ON "VitreumAdminRelationshipFacts" ("TenantId", "CustomerId", "FactKey", "Status");

            CREATE TABLE "VitreumAdminFollowUps" (
              "Id" uuid PRIMARY KEY,
              "TenantId" uuid NOT NULL,
              "CustomerId" uuid NOT NULL,
              "ConversationId" uuid NULL,
              "IdempotencyKey" varchar(256) NOT NULL,
              "DueAt" timestamptz NOT NULL,
              "Reason" varchar(1024) NOT NULL,
              "Status" varchar(32) NOT NULL,
              "CreatedAt" timestamptz NOT NULL,
              "CompletedAt" timestamptz NULL
            );
            CREATE UNIQUE INDEX "IX_AdminFollowUp_Idempotency"
              ON "VitreumAdminFollowUps" ("TenantId", "IdempotencyKey");
            CREATE INDEX "IX_VitreumAdminFollowUps_TenantId_Status_DueAt"
              ON "VitreumAdminFollowUps" ("TenantId", "Status", "DueAt");
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TABLE IF EXISTS "VitreumAdminFollowUps";
            DROP TABLE IF EXISTS "VitreumAdminRelationshipFacts";
            DROP TABLE IF EXISTS "VitreumAdminMessages";
            DROP TABLE IF EXISTS "VitreumAdminConversations";
            DROP TABLE IF EXISTS "VitreumAdminCustomers";
            """);
    }
}
