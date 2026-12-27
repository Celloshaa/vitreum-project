using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Vitreum.Social.Migrations;

[DbContext(typeof(VitreumSocialDbContext))]
[Migration("20261226120000_E03AccountBinding")]
internal sealed class E03AccountBinding : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TABLE "VitreumProviderApiKeys" (
                "Id" uuid NOT NULL,
                "Provider" text NOT NULL,
                "Alias" text NOT NULL,
                "SecretReference" text NOT NULL,
                "WebhookSecretReference" text NOT NULL,
                CONSTRAINT "PK_VitreumProviderApiKeys" PRIMARY KEY ("Id"),
                CONSTRAINT "AK_VitreumProviderApiKeys_Provider_Alias" UNIQUE ("Provider", "Alias")
            );

            INSERT INTO "VitreumProviderApiKeys"
                ("Id", "Provider", "Alias", "SecretReference", "WebhookSecretReference")
            VALUES
                ('0193a420-0001-7000-8000-000000000001', 'zernio', 'instagramProvider_1',
                 'private/credentials/zernio.api_key', 'private/credentials/zernio.webhook_secret_1'),
                ('0193a420-0002-7000-8000-000000000002', 'zernio', 'instagramProvider_2',
                 'private/credentials/instagramProvider_2', 'private/credentials/zernio.webhook_secret_2')
            ON CONFLICT ("Provider", "Alias") DO NOTHING;

            CREATE TABLE "VitreumUserProviderConnections" (
                "Id" uuid NOT NULL,
                "TenantId" uuid NOT NULL,
                "UserId" uuid NOT NULL,
                "ApiKeyId" uuid NOT NULL,
                "Provider" text NOT NULL,
                "Platform" text NOT NULL,
                CONSTRAINT "PK_VitreumUserProviderConnections" PRIMARY KEY ("Id"),
                CONSTRAINT "FK_VitreumUserProviderConnections_ProviderApiKeys_ApiKeyId"
                    FOREIGN KEY ("ApiKeyId") REFERENCES "VitreumProviderApiKeys" ("Id") ON DELETE RESTRICT,
                CONSTRAINT "AK_VitreumUserProviderConnections_Scope" UNIQUE ("TenantId", "UserId", "Id")
            );

            CREATE UNIQUE INDEX "IX_VitreumUserProviderConnections_User_Provider_Platform"
                ON "VitreumUserProviderConnections" ("TenantId", "UserId", "Provider", "Platform");

            ALTER TABLE "VitreumInstagramAccounts"
                ADD COLUMN "OwnerUserId" uuid,
                ADD COLUMN "UserProviderConnectionId" uuid,
                ADD COLUMN "NativeIdentityNamespace" text,
                ADD COLUMN "VerifiedNativeAccountId" text,
                ADD COLUMN "AuthorizationGeneration" bigint NOT NULL DEFAULT 0,
                ADD COLUMN "HealthCode" text,
                ADD COLUMN "NeedsReconnect" boolean,
                ADD COLUMN "IssuesJson" jsonb,
                ADD COLUMN "ObservedAt" timestamp with time zone,
                ADD COLUMN "SourceEventId" text;

            DO $backfill$
            BEGIN
                IF to_regclass('"VitreumUsers"') IS NOT NULL THEN
                    EXECUTE $sql$
                        UPDATE "VitreumInstagramAccounts" AS account
                        SET "OwnerUserId" = owner."Id"
                        FROM (
                            SELECT "TenantId", min("Id"::text)::uuid AS "Id", count(*) AS "UserCount"
                            FROM "VitreumUsers"
                            GROUP BY "TenantId"
                        ) AS owner
                        WHERE account."OwnerUserId" IS NULL
                          AND account."TenantId" = owner."TenantId"
                          AND owner."UserCount" = 1
                    $sql$;
                END IF;
            END
            $backfill$;

            INSERT INTO "VitreumUserProviderConnections"
                ("Id", "TenantId", "UserId", "ApiKeyId", "Provider", "Platform")
            SELECT
                md5('provider-connection:' || account."TenantId"::text || ':' || account."OwnerUserId"::text)::uuid,
                account."TenantId",
                account."OwnerUserId",
                '0193a420-0001-7000-8000-000000000001',
                'zernio',
                'instagram'
            FROM "VitreumInstagramAccounts" AS account
            WHERE account."OwnerUserId" IS NOT NULL
            ON CONFLICT ("TenantId", "UserId", "Provider", "Platform") DO NOTHING;

            UPDATE "VitreumInstagramAccounts" AS account
            SET "UserProviderConnectionId" = connection."Id",
                "NativeIdentityNamespace" = 'zernio',
                "VerifiedNativeAccountId" = NULL,
                "AuthorizationGeneration" = CASE
                    WHEN account."AuthorizationGeneration" = 0 THEN 1
                    ELSE account."AuthorizationGeneration"
                END
            FROM "VitreumUserProviderConnections" AS connection
            WHERE account."OwnerUserId" = connection."UserId"
              AND account."TenantId" = connection."TenantId"
              AND connection."Provider" = 'zernio'
              AND connection."Platform" = 'instagram';

            DROP INDEX IF EXISTS "IX_VitreumInstagramAccounts_TenantId";
            DROP INDEX IF EXISTS "IX_VitreumInstagramAccounts_ProviderAccountId";
            DROP INDEX IF EXISTS "IX_VitreumInstagramAccounts_PlatformUserId";

            CREATE UNIQUE INDEX "IX_VitreumInstagramAccounts_Connection_ProviderAccount"
                ON "VitreumInstagramAccounts" ("UserProviderConnectionId", "ProviderAccountId");
            CREATE INDEX "IX_VitreumInstagramAccounts_Owner_Connection"
                ON "VitreumInstagramAccounts" ("TenantId", "OwnerUserId", "UserProviderConnectionId");
            CREATE INDEX "IX_VitreumInstagramAccounts_Connection_PlatformUser"
                ON "VitreumInstagramAccounts" ("UserProviderConnectionId", "PlatformUserId");

            ALTER TABLE "VitreumInstagramAccounts"
                ADD CONSTRAINT "FK_VitreumInstagramAccounts_UserProviderConnections_Scope"
                FOREIGN KEY ("TenantId", "OwnerUserId", "UserProviderConnectionId")
                REFERENCES "VitreumUserProviderConnections" ("TenantId", "UserId", "Id")
                ON DELETE RESTRICT;

            ALTER TABLE "VitreumInstagramConnectAttempts"
                ADD COLUMN "OwnerUserId" uuid,
                ADD COLUMN "ApiKeyId" uuid,
                ADD COLUMN "ConnectionId" text;

            DO $backfill_attempts$
            BEGIN
                IF to_regclass('"VitreumUsers"') IS NOT NULL THEN
                    EXECUTE $sql$
                        UPDATE "VitreumInstagramConnectAttempts" AS attempt
                        SET "OwnerUserId" = owner."Id"
                        FROM (
                            SELECT "TenantId", min("Id"::text)::uuid AS "Id", count(*) AS "UserCount"
                            FROM "VitreumUsers"
                            GROUP BY "TenantId"
                        ) AS owner
                        WHERE attempt."OwnerUserId" IS NULL
                          AND attempt."TenantId" = owner."TenantId"
                          AND owner."UserCount" = 1
                    $sql$;
                END IF;
            END
            $backfill_attempts$;

            UPDATE "VitreumInstagramConnectAttempts"
            SET "ApiKeyId" = '0193a420-0001-7000-8000-000000000001'
            WHERE "OwnerUserId" IS NOT NULL;

            DELETE FROM "VitreumInstagramConnectAttempts"
            WHERE "OwnerUserId" IS NULL OR "ApiKeyId" IS NULL;

            ALTER TABLE "VitreumInstagramConnectAttempts"
                ALTER COLUMN "OwnerUserId" SET NOT NULL,
                ALTER COLUMN "ApiKeyId" SET NOT NULL,
                ADD CONSTRAINT "FK_VitreumInstagramConnectAttempts_ProviderApiKeys_ApiKeyId"
                    FOREIGN KEY ("ApiKeyId") REFERENCES "VitreumProviderApiKeys" ("Id") ON DELETE RESTRICT;

            DROP INDEX IF EXISTS "IX_VitreumInstagramConnectAttempts_TenantId";
            CREATE UNIQUE INDEX "IX_VitreumInstagramConnectAttempts_Tenant_Owner"
                ON "VitreumInstagramConnectAttempts" ("TenantId", "OwnerUserId");
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP INDEX IF EXISTS "IX_VitreumInstagramConnectAttempts_Tenant_Owner";
            ALTER TABLE "VitreumInstagramConnectAttempts"
                DROP CONSTRAINT IF EXISTS "FK_VitreumInstagramConnectAttempts_ProviderApiKeys_ApiKeyId",
                DROP COLUMN IF EXISTS "ConnectionId",
                DROP COLUMN IF EXISTS "ApiKeyId",
                DROP COLUMN IF EXISTS "OwnerUserId";
            CREATE UNIQUE INDEX "IX_VitreumInstagramConnectAttempts_TenantId"
                ON "VitreumInstagramConnectAttempts" ("TenantId");

            ALTER TABLE "VitreumInstagramAccounts"
                DROP CONSTRAINT IF EXISTS "FK_VitreumInstagramAccounts_UserProviderConnections_Scope";
            DROP INDEX IF EXISTS "IX_VitreumInstagramAccounts_Connection_PlatformUser";
            DROP INDEX IF EXISTS "IX_VitreumInstagramAccounts_Owner_Connection";
            DROP INDEX IF EXISTS "IX_VitreumInstagramAccounts_Connection_ProviderAccount";
            ALTER TABLE "VitreumInstagramAccounts"
                DROP COLUMN IF EXISTS "SourceEventId",
                DROP COLUMN IF EXISTS "ObservedAt",
                DROP COLUMN IF EXISTS "IssuesJson",
                DROP COLUMN IF EXISTS "NeedsReconnect",
                DROP COLUMN IF EXISTS "HealthCode",
                DROP COLUMN IF EXISTS "AuthorizationGeneration",
                DROP COLUMN IF EXISTS "VerifiedNativeAccountId",
                DROP COLUMN IF EXISTS "NativeIdentityNamespace",
                DROP COLUMN IF EXISTS "UserProviderConnectionId",
                DROP COLUMN IF EXISTS "OwnerUserId";
            CREATE UNIQUE INDEX "IX_VitreumInstagramAccounts_TenantId" ON "VitreumInstagramAccounts" ("TenantId");
            CREATE UNIQUE INDEX "IX_VitreumInstagramAccounts_ProviderAccountId" ON "VitreumInstagramAccounts" ("ProviderAccountId");
            CREATE UNIQUE INDEX "IX_VitreumInstagramAccounts_PlatformUserId" ON "VitreumInstagramAccounts" ("PlatformUserId");

            DROP TABLE IF EXISTS "VitreumUserProviderConnections";
            DROP TABLE IF EXISTS "VitreumProviderApiKeys";
            """);
    }
}
