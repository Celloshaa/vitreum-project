using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Vitreum.Knowledge.Migrations;

[DbContext(typeof(VitreumKnowledgeDbContext))]
[Migration("20261223120000_BusinessMemory")]
internal sealed class BusinessMemory : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE EXTENSION IF NOT EXISTS vector;

            CREATE TABLE "MemoryState" (
              "TenantId" uuid PRIMARY KEY,
              "Revision" bigint NOT NULL DEFAULT 0,
              "Style" varchar(16) NOT NULL DEFAULT 'match',
              CONSTRAINT "CK_MemoryState_Revision" CHECK ("Revision" >= 0),
              CONSTRAINT "CK_MemoryState_Style" CHECK ("Style" IN ('match','formal','casual','concise'))
            );

            CREATE TABLE "MemoryTurn" (
              "TenantId" uuid NOT NULL,
              "OwnerId" uuid NOT NULL,
              "ClientMessageId" uuid NOT NULL,
              "Sequence" bigint NOT NULL,
              "CreatedAt" timestamptz NOT NULL,
              "Text" text NULL,
              "Reply" text NULL,
              "ErrorCode" text NULL,
              "MemoryChanged" boolean NOT NULL,
              PRIMARY KEY ("TenantId", "OwnerId", "ClientMessageId"),
              CONSTRAINT "CK_MemoryTurn_Sequence" CHECK ("Sequence" > 0),
              CONSTRAINT "CK_MemoryTurn_Terminal" CHECK (
                (NULLIF(BTRIM("Reply"), '') IS NOT NULL AND "ErrorCode" IS NULL) OR
                ("Reply" IS NULL AND NULLIF(BTRIM("ErrorCode"), '') IS NOT NULL)
              ),
              CONSTRAINT "CK_MemoryTurn_ErrorNoMutation" CHECK (
                NOT ("MemoryChanged" AND "ErrorCode" IS NOT NULL)
              )
            );
            CREATE UNIQUE INDEX "IX_MemoryTurn_Sequence"
              ON "MemoryTurn" ("TenantId", "OwnerId", "Sequence");

            CREATE TABLE "MemoryMedia" (
              "TenantId" uuid NOT NULL,
              "MediaId" uuid NOT NULL,
              "OwnerId" uuid NOT NULL,
              "ClientMessageId" uuid NOT NULL,
              "Ordinal" integer NOT NULL,
              "ContentType" text NOT NULL,
              "Bytes" bytea NOT NULL,
              PRIMARY KEY ("TenantId", "MediaId"),
              CONSTRAINT "FK_MemoryMedia_Turn" FOREIGN KEY ("TenantId", "OwnerId", "ClientMessageId")
                REFERENCES "MemoryTurn" ("TenantId", "OwnerId", "ClientMessageId") ON DELETE RESTRICT,
              CONSTRAINT "CK_MemoryMedia_Ordinal" CHECK ("Ordinal" >= 0),
              CONSTRAINT "CK_MemoryMedia_Bytes" CHECK (octet_length("Bytes") > 0),
              CONSTRAINT "CK_MemoryMedia_ContentType" CHECK (NULLIF(BTRIM("ContentType"), '') IS NOT NULL)
            );
            CREATE UNIQUE INDEX "IX_MemoryMedia_TurnOrdinal"
              ON "MemoryMedia" ("TenantId", "OwnerId", "ClientMessageId", "Ordinal");

            CREATE TABLE "MemoryItem" (
              "TenantId" uuid NOT NULL,
              "ItemId" uuid NOT NULL,
              "CurrentVersionId" uuid NULL,
              "UpdatedAt" timestamptz NOT NULL,
              PRIMARY KEY ("TenantId", "ItemId")
            );
            CREATE INDEX "IX_MemoryItem_ActiveList"
              ON "MemoryItem" ("TenantId", "UpdatedAt" DESC, "ItemId")
              WHERE "CurrentVersionId" IS NOT NULL;

            CREATE TABLE "MemoryVersion" (
              "TenantId" uuid NOT NULL,
              "ItemId" uuid NOT NULL,
              "VersionId" uuid NOT NULL,
              "VersionNo" integer NOT NULL,
              "Statement" text NOT NULL,
              "CreatedAt" timestamptz NOT NULL,
              "UpdatedAt" timestamptz NOT NULL,
              "OriginOwnerId" uuid NULL,
              "OriginClientMessageId" uuid NULL,
              "LegacyKind" text NULL,
              "LegacyKey" text NULL,
              "LegacyEffectiveFrom" timestamptz NULL,
              "LegacyEffectiveUntil" timestamptz NULL,
              "LegacyStatus" text NULL,
              "LegacySourceName" text NULL,
              "LegacySourceUri" text NULL,
              PRIMARY KEY ("TenantId", "ItemId", "VersionId"),
              CONSTRAINT "FK_MemoryVersion_Item" FOREIGN KEY ("TenantId", "ItemId")
                REFERENCES "MemoryItem" ("TenantId", "ItemId") ON DELETE RESTRICT,
              CONSTRAINT "FK_MemoryVersion_OriginTurn" FOREIGN KEY ("TenantId", "OriginOwnerId", "OriginClientMessageId")
                REFERENCES "MemoryTurn" ("TenantId", "OwnerId", "ClientMessageId") ON DELETE RESTRICT,
              CONSTRAINT "CK_MemoryVersion_VersionNo" CHECK ("VersionNo" > 0),
              CONSTRAINT "CK_MemoryVersion_Statement" CHECK (NULLIF(BTRIM("Statement"), '') IS NOT NULL),
              CONSTRAINT "CK_MemoryVersion_Origin" CHECK (
                ("OriginOwnerId" IS NULL) = ("OriginClientMessageId" IS NULL)
              )
            );
            CREATE UNIQUE INDEX "IX_MemoryVersion_Version"
              ON "MemoryVersion" ("TenantId", "VersionId");
            CREATE UNIQUE INDEX "IX_MemoryVersion_ItemVersion"
              ON "MemoryVersion" ("TenantId", "ItemId", "VersionNo");

            ALTER TABLE "MemoryItem"
              ADD CONSTRAINT "FK_MemoryItem_CurrentVersion"
              FOREIGN KEY ("TenantId", "ItemId", "CurrentVersionId")
              REFERENCES "MemoryVersion" ("TenantId", "ItemId", "VersionId") ON DELETE RESTRICT;

            CREATE TABLE "MemoryTextVector" (
              "TenantId" uuid NOT NULL,
              "VersionId" uuid NOT NULL,
              "Profile" text NOT NULL,
              "Embedding" vector NOT NULL,
              PRIMARY KEY ("TenantId", "VersionId"),
              CONSTRAINT "FK_MemoryTextVector_Version" FOREIGN KEY ("TenantId", "VersionId")
                REFERENCES "MemoryVersion" ("TenantId", "VersionId") ON DELETE CASCADE,
              CONSTRAINT "CK_MemoryTextVector_Profile" CHECK (NULLIF(BTRIM("Profile"), '') IS NOT NULL)
            );
            CREATE INDEX "IX_MemoryTextVector_Profile"
              ON "MemoryTextVector" ("TenantId", "Profile");

            CREATE TABLE "MemoryVersionImage" (
              "TenantId" uuid NOT NULL,
              "ItemId" uuid NOT NULL,
              "VersionId" uuid NOT NULL,
              "MediaId" uuid NOT NULL,
              PRIMARY KEY ("TenantId", "ItemId", "VersionId", "MediaId"),
              CONSTRAINT "FK_MemoryVersionImage_Version" FOREIGN KEY ("TenantId", "ItemId", "VersionId")
                REFERENCES "MemoryVersion" ("TenantId", "ItemId", "VersionId") ON DELETE CASCADE,
              CONSTRAINT "FK_MemoryVersionImage_Media" FOREIGN KEY ("TenantId", "MediaId")
                REFERENCES "MemoryMedia" ("TenantId", "MediaId") ON DELETE RESTRICT
            );
            CREATE INDEX "IX_MemoryVersionImage_Version"
              ON "MemoryVersionImage" ("TenantId", "VersionId");
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TABLE IF EXISTS "MemoryVersionImage";
            DROP TABLE IF EXISTS "MemoryTextVector";
            ALTER TABLE "MemoryItem" DROP CONSTRAINT IF EXISTS "FK_MemoryItem_CurrentVersion";
            DROP TABLE IF EXISTS "MemoryVersion";
            DROP TABLE IF EXISTS "MemoryItem";
            DROP TABLE IF EXISTS "MemoryMedia";
            DROP TABLE IF EXISTS "MemoryTurn";
            DROP TABLE IF EXISTS "MemoryState";
            """);
    }
}
