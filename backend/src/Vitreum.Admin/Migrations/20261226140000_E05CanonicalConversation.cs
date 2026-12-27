using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Vitreum.Admin.Migrations;

[DbContext(typeof(VitreumAdminDbContext))]
[Migration("20261226140000_E05CanonicalConversation")]
internal sealed class E05CanonicalConversation : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE "VitreumConversations" (
          "Id" uuid NOT NULL,
          "TenantId" uuid NOT NULL,
          "OwnerUserId" uuid NOT NULL,
          "BindingId" uuid NULL,
          "BindingGeneration" bigint NULL,
          "Platform" text NOT NULL,
          "CounterpartyNamespace" text NOT NULL,
          "CounterpartyNativeId" text NOT NULL,
          "InteractionType" text NOT NULL,
          "Revision" bigint NOT NULL DEFAULT 0,
          "AutomationMode" text NOT NULL,
          "Transient" jsonb NULL,
          "CompactionSummary" text NULL,
          "CompactedThroughSequence" bigint NULL,
          "ProviderStandby" boolean NOT NULL DEFAULT false,
          "ProviderControlChangedAt" timestamptz NULL,
          "AutomationBlockedAt" timestamptz NULL,
          "AutomationControlChangedAt" timestamptz NULL,
          "LastInboundAt" timestamptz NULL,
          "LastOutboundAt" timestamptz NULL,
          "CreatedAt" timestamptz NOT NULL,
          "UpdatedAt" timestamptz NOT NULL,
          CONSTRAINT "PK_VitreumConversations" PRIMARY KEY ("Id"),
          CONSTRAINT "AK_VitreumConversations_Tenant_Id" UNIQUE ("TenantId", "Id"),
          CONSTRAINT "CK_VitreumConversations_Scope" CHECK (
            ("AutomationMode" = 'quarantined' AND "BindingId" IS NULL AND "BindingGeneration" IS NULL AND "InteractionType" IN ('dm','comment')) OR
            ("InteractionType" = 'kb_chat' AND "BindingId" IS NULL AND "BindingGeneration" IS NULL) OR
            ("InteractionType" IN ('dm','comment') AND "BindingId" IS NOT NULL AND "BindingGeneration" IS NOT NULL)
          )
        );

        CREATE TABLE "VitreumConversationMessages" (
          "Id" uuid NOT NULL,
          "TenantId" uuid NOT NULL,
          "ConversationId" uuid NOT NULL,
          "Sequence" bigint NOT NULL,
          "SourceIdentity" text NOT NULL,
          "Actor" text NOT NULL,
          "AuthorIdentityNamespace" text NULL,
          "AuthorNativeId" text NULL,
          "Text" text NOT NULL,
          "Transcript" text NULL,
          "OccurredAt" timestamptz NULL,
          "RecordedAt" timestamptz NOT NULL,
          "ProviderThreadId" text NULL,
          "ProviderMessageId" text NULL,
          "PostId" text NULL,
          "ParentProviderMessageId" text NULL,
          "ReplyToMessageId" uuid NULL,
          "ContentState" text NOT NULL,
          "Visibility" text NOT NULL,
          "SourceUpdatedAt" timestamptz NULL,
          "ResultReferences" jsonb NULL,
          CONSTRAINT "PK_VitreumConversationMessages" PRIMARY KEY ("Id"),
          CONSTRAINT "AK_VitreumConversationMessages_Tenant_Id" UNIQUE ("TenantId", "Id"),
          CONSTRAINT "FK_VitreumConversationMessages_Conversation" FOREIGN KEY ("TenantId", "ConversationId")
            REFERENCES "VitreumConversations" ("TenantId", "Id") ON DELETE RESTRICT
        );

        CREATE TABLE "VitreumConversationMedia" (
          "Id" uuid NOT NULL,
          "TenantId" uuid NOT NULL,
          "MessageId" uuid NOT NULL,
          "Ordinal" integer NOT NULL,
          "Kind" text NOT NULL,
          "ContentType" text NULL,
          "Bytes" bytea NULL,
          "ProviderAttachmentId" text NULL,
          "SourceReference" text NULL,
          "UnavailableReason" text NULL,
          CONSTRAINT "PK_VitreumConversationMedia" PRIMARY KEY ("Id"),
          CONSTRAINT "FK_VitreumConversationMedia_Message" FOREIGN KEY ("TenantId", "MessageId")
            REFERENCES "VitreumConversationMessages" ("TenantId", "Id") ON DELETE RESTRICT
        );

        CREATE TABLE "VitreumConversationEffectLinks" (
          "MessageId" uuid NOT NULL,
          "PartIndex" integer NOT NULL,
          "OperationId" uuid NOT NULL,
          CONSTRAINT "PK_VitreumConversationEffectLinks" PRIMARY KEY ("MessageId", "PartIndex"),
          CONSTRAINT "FK_VitreumConversationEffectLinks_Message" FOREIGN KEY ("MessageId")
            REFERENCES "VitreumConversationMessages" ("Id") ON DELETE RESTRICT
        );

        CREATE UNIQUE INDEX "UX_VitreumConversations_KbOwner"
          ON "VitreumConversations" ("TenantId", "OwnerUserId", "InteractionType")
          WHERE "InteractionType" = 'kb_chat';
        CREATE UNIQUE INDEX "UX_VitreumConversations_NativeScope"
          ON "VitreumConversations" ("TenantId", "OwnerUserId", "BindingId", "BindingGeneration", "Platform", "CounterpartyNamespace", "CounterpartyNativeId", "InteractionType")
          WHERE "BindingId" IS NOT NULL AND "InteractionType" IN ('dm','comment');
        CREATE INDEX "IX_VitreumConversations_Binding"
          ON "VitreumConversations" ("TenantId", "BindingId", "BindingGeneration");

        CREATE UNIQUE INDEX "UX_VitreumConversationMessages_Sequence"
          ON "VitreumConversationMessages" ("TenantId", "ConversationId", "Sequence");
        CREATE UNIQUE INDEX "UX_VitreumConversationMessages_SourceIdentity"
          ON "VitreumConversationMessages" ("TenantId", "ConversationId", "SourceIdentity");
        CREATE INDEX "IX_VitreumConversationMessages_ProviderMessage"
          ON "VitreumConversationMessages" ("TenantId", "ProviderMessageId")
          WHERE "ProviderMessageId" IS NOT NULL;
        CREATE INDEX "IX_VitreumConversationMessages_ProviderThread"
          ON "VitreumConversationMessages" ("TenantId", "ProviderThreadId")
          WHERE "ProviderThreadId" IS NOT NULL;
        CREATE INDEX "IX_VitreumConversationMessages_Post"
          ON "VitreumConversationMessages" ("TenantId", "PostId")
          WHERE "PostId" IS NOT NULL;
        CREATE INDEX "IX_VitreumConversationMessages_Parent"
          ON "VitreumConversationMessages" ("TenantId", "ParentProviderMessageId")
          WHERE "ParentProviderMessageId" IS NOT NULL;
        CREATE INDEX "IX_VitreumConversationMessages_Occurred"
          ON "VitreumConversationMessages" ("ConversationId", "OccurredAt", "Id");

        CREATE UNIQUE INDEX "UX_VitreumConversationMedia_Ordinal"
          ON "VitreumConversationMedia" ("TenantId", "MessageId", "Ordinal");
        CREATE UNIQUE INDEX "UX_VitreumConversationEffectLinks_Operation"
          ON "VitreumConversationEffectLinks" ("OperationId");

        DO $binding_fk$
        BEGIN
          IF to_regclass('"VitreumInstagramAccounts"') IS NOT NULL THEN
            ALTER TABLE "VitreumConversations"
              ADD CONSTRAINT "FK_VitreumConversations_InstagramAccount"
              FOREIGN KEY ("BindingId") REFERENCES "VitreumInstagramAccounts" ("Id") ON DELETE RESTRICT;
          END IF;
        END
        $binding_fk$;

        CREATE TEMP TABLE "_legacy_conversation_map" (
          "OldConversationId" uuid PRIMARY KEY,
          "RootId" uuid NOT NULL,
          "TenantId" uuid NOT NULL,
          "OwnerUserId" uuid NOT NULL,
          "BindingId" uuid NULL,
          "BindingGeneration" bigint NULL,
          "Platform" text NOT NULL,
          "CounterpartyNamespace" text NOT NULL,
          "CounterpartyNativeId" text NOT NULL,
          "VerifiedNativeId" text NULL,
          "InteractionType" text NOT NULL,
          "AutomationMode" text NOT NULL,
          "ProviderStandby" boolean NOT NULL,
          "ProviderControlChangedAt" timestamptz NULL,
          "AutomationBlockedAt" timestamptz NULL,
          "AutomationControlChangedAt" timestamptz NULL,
          "OldCreatedAt" timestamptz NOT NULL,
          "OldUpdatedAt" timestamptz NOT NULL,
          "LastInboundAt" timestamptz NULL,
          "LastOutboundAt" timestamptz NULL,
          "PendingAiRevision" bigint NULL,
          "ProcessingAiRevision" bigint NULL
        );

        INSERT INTO "_legacy_conversation_map"
        SELECT
          c."Id",
          CASE WHEN r."Resolved"
            THEN md5('conversation:' || c."TenantId"::text || ':' || binding."OwnerUserId"::text || ':' ||
                     c."AccountBindingId"::text || ':' || binding."AuthorizationGeneration"::text || ':' ||
                     conn."Platform" || ':' || binding."ProviderAccountId" || ':' ||
                     btrim(customer."ProviderCustomerId") || ':' || mapped."InteractionType")::uuid
            ELSE md5('legacy-conversation:' || c."Id"::text)::uuid
          END,
          c."TenantId",
          CASE WHEN r."Resolved" THEN binding."OwnerUserId" ELSE '00000000-0000-0000-0000-000000000000'::uuid END,
          CASE WHEN r."Resolved" THEN binding."Id" ELSE NULL END,
          CASE WHEN r."Resolved" THEN binding."AuthorizationGeneration" ELSE NULL END,
          CASE WHEN r."Resolved" THEN conn."Platform" ELSE 'unresolved' END,
          CASE WHEN r."Resolved" THEN conn."Platform" || ':' || binding."ProviderAccountId" ELSE 'unresolved' END,
          CASE WHEN r."Resolved" THEN btrim(customer."ProviderCustomerId") ELSE 'legacy:' || c."Id"::text END,
          CASE WHEN r."Resolved" THEN binding."VerifiedNativeAccountId" ELSE NULL END,
          mapped."InteractionType",
          CASE WHEN NOT r."Resolved" THEN 'quarantined'
               WHEN c."Ownership" = 'ai' THEN 'ai'
               ELSE 'human'
          END,
          c."ProviderStandby",
          c."ProviderControlChangedAt",
          c."AutomationBlockedAt",
          c."AutomationControlChangedAt",
          c."CreatedAt",
          c."UpdatedAt",
          c."LastInboundAt",
          c."LastOutboundAt",
          c."PendingAiRevision",
          c."ProcessingAiRevision"
        FROM "VitreumAdminConversations" c
        LEFT JOIN "VitreumInstagramAccounts" binding
          ON binding."Id" = c."AccountBindingId" AND binding."TenantId" = c."TenantId"
        LEFT JOIN "VitreumUserProviderConnections" conn
          ON conn."Id" = binding."UserProviderConnectionId"
         AND conn."TenantId" = binding."TenantId"
         AND conn."UserId" = binding."OwnerUserId"
        LEFT JOIN "VitreumAdminCustomers" customer
          ON customer."Id" = c."CustomerId" AND customer."TenantId" = c."TenantId"
        CROSS JOIN LATERAL (
          SELECT CASE WHEN c."Channel" = 'public_comment' THEN 'comment' ELSE 'dm' END AS "InteractionType"
        ) mapped
        CROSS JOIN LATERAL (
          SELECT (
            c."AccountBindingId" IS NOT NULL AND
            binding."Id" IS NOT NULL AND
            binding."OwnerUserId" IS NOT NULL AND
            binding."AuthorizationGeneration" > 0 AND
            NULLIF(btrim(binding."NativeIdentityNamespace"), '') IS NOT NULL AND
            conn."Id" IS NOT NULL AND
            NULLIF(btrim(customer."ProviderCustomerId"), '') IS NOT NULL AND
            c."Channel" IN ('dm','public_comment')
          ) AS "Resolved"
        ) r;

        WITH grouped AS (
          SELECT
            m."RootId",
            m."TenantId",
            m."OwnerUserId",
            m."BindingId",
            m."BindingGeneration",
            m."Platform",
            m."CounterpartyNamespace",
            m."CounterpartyNativeId",
            m."InteractionType",
            CASE WHEN bool_or(m."AutomationMode" = 'quarantined') THEN 'quarantined'
                 WHEN bool_and(m."AutomationMode" = 'ai') THEN 'ai'
                 ELSE 'human'
            END AS "AutomationMode",
            bool_or(m."ProviderStandby") AS "ProviderStandby",
            max(m."ProviderControlChangedAt") AS "ProviderControlChangedAt",
            max(m."AutomationBlockedAt") AS "AutomationBlockedAt",
            max(m."AutomationControlChangedAt") AS "AutomationControlChangedAt",
            min(m."OldCreatedAt") AS "CreatedAt",
            max(m."OldUpdatedAt") AS "UpdatedAt",
            max(m."LastInboundAt") AS "LastInboundAt",
            max(m."LastOutboundAt") AS "LastOutboundAt"
          FROM "_legacy_conversation_map" m
          GROUP BY m."RootId", m."TenantId", m."OwnerUserId", m."BindingId", m."BindingGeneration",
                   m."Platform", m."CounterpartyNamespace", m."CounterpartyNativeId", m."InteractionType"
        )
        INSERT INTO "VitreumConversations" (
          "Id", "TenantId", "OwnerUserId", "BindingId", "BindingGeneration", "Platform",
          "CounterpartyNamespace", "CounterpartyNativeId", "InteractionType", "Revision",
          "AutomationMode", "Transient", "CompactionSummary", "CompactedThroughSequence",
          "ProviderStandby", "ProviderControlChangedAt", "AutomationBlockedAt", "AutomationControlChangedAt",
          "LastInboundAt", "LastOutboundAt", "CreatedAt", "UpdatedAt")
        SELECT
          "RootId", "TenantId", "OwnerUserId", "BindingId", "BindingGeneration", "Platform",
          "CounterpartyNamespace", "CounterpartyNativeId", "InteractionType", 0,
          "AutomationMode", NULL, NULL, NULL,
          "ProviderStandby", "ProviderControlChangedAt", "AutomationBlockedAt", "AutomationControlChangedAt",
          "LastInboundAt", "LastOutboundAt", "CreatedAt", "UpdatedAt"
        FROM grouped;

        CREATE TEMP TABLE "_legacy_native_messages" (
          "Id" uuid PRIMARY KEY,
          "TenantId" uuid NOT NULL,
          "OldConversationId" uuid NOT NULL,
          "RootId" uuid NOT NULL,
          "ConversationRevision" bigint NOT NULL,
          "SourceIdentity" text NOT NULL,
          "Actor" text NOT NULL,
          "AuthorIdentityNamespace" text NULL,
          "AuthorNativeId" text NULL,
          "Text" text NOT NULL,
          "Transcript" text NULL,
          "OccurredAt" timestamptz NOT NULL,
          "RecordedAt" timestamptz NOT NULL,
          "ProviderThreadId" text NULL,
          "ProviderMessageId" text NULL,
          "PostId" text NULL,
          "ParentProviderMessageId" text NULL,
          "ContentState" text NOT NULL,
          "Visibility" text NOT NULL,
          "SourceUpdatedAt" timestamptz NULL,
          "ResultReferences" jsonb NULL,
          "Sequence" bigint NULL
        );

        INSERT INTO "_legacy_native_messages" (
          "Id", "TenantId", "OldConversationId", "RootId", "ConversationRevision", "SourceIdentity", "Actor",
          "AuthorIdentityNamespace", "AuthorNativeId", "Text", "Transcript", "OccurredAt", "RecordedAt",
          "ProviderThreadId", "ProviderMessageId", "PostId", "ParentProviderMessageId",
          "ContentState", "Visibility", "SourceUpdatedAt", "ResultReferences")
        SELECT
          msg."Id",
          msg."TenantId",
          oldc."Id",
          m."RootId",
          msg."ConversationRevision",
          COALESCE(
            msg."CommandIdentity",
            CASE WHEN msg."ProviderMessageId" IS NOT NULL
              THEN 'provider-message:' || msg."ProviderMessageId"
              ELSE 'legacy-message:' || msg."Id"::text
            END),
          CASE WHEN msg."Direction" = 'inbound' THEN 'customer'
               WHEN msg."Actor" IN ('human','page') THEN msg."Actor"
               ELSE 'assistant'
          END,
          m."CounterpartyNamespace",
          CASE WHEN msg."Direction" = 'inbound' THEN m."CounterpartyNativeId" ELSE m."VerifiedNativeId" END,
          COALESCE(msg."Text", ''),
          msg."Transcript",
          msg."OccurredAt",
          msg."OccurredAt",
          CASE WHEN m."InteractionType" = 'dm' THEN oldc."ProviderConversationId" ELSE NULL END,
          msg."ProviderMessageId",
          CASE WHEN m."InteractionType" = 'comment' THEN oldc."PlatformPostId" ELSE NULL END,
          msg."ReplyToProviderMessageId",
          CASE WHEN msg."ProviderDeletedAt" IS NOT NULL THEN 'deleted'
               WHEN msg."ProviderContentChangedAt" IS NOT NULL THEN 'edited'
               ELSE 'observed'
          END,
          CASE WHEN msg."ProviderDeletedAt" IS NOT NULL THEN 'hidden' ELSE 'visible' END,
          COALESCE(msg."ProviderDeletedAt", msg."ProviderContentChangedAt"),
          CASE WHEN msg."ProviderReadAt" IS NOT NULL
            THEN jsonb_build_object('providerReadAt', msg."ProviderReadAt")
            ELSE NULL
          END
        FROM "VitreumAdminMessages" msg
        JOIN "VitreumAdminConversations" oldc
          ON oldc."Id" = msg."ConversationId" AND oldc."TenantId" = msg."TenantId"
        JOIN "_legacy_conversation_map" m ON m."OldConversationId" = oldc."Id";

        INSERT INTO "_legacy_native_messages" (
          "Id", "TenantId", "OldConversationId", "RootId", "ConversationRevision", "SourceIdentity", "Actor",
          "AuthorIdentityNamespace", "AuthorNativeId", "Text", "Transcript", "OccurredAt", "RecordedAt",
          "ProviderThreadId", "ProviderMessageId", "PostId", "ParentProviderMessageId",
          "ContentState", "Visibility", "SourceUpdatedAt", "ResultReferences")
        SELECT
          oldc."Id",
          oldc."TenantId",
          oldc."Id",
          m."RootId",
          oldc."Revision",
          'comment:' || oldc."PlatformCommentId",
          'customer',
          m."CounterpartyNamespace",
          m."CounterpartyNativeId",
          COALESCE(act."Text", ''),
          NULL,
          COALESCE(act."OccurredAt", oldc."CreatedAt"),
          COALESCE(act."OccurredAt", oldc."CreatedAt"),
          NULL,
          oldc."PlatformCommentId",
          oldc."PlatformPostId",
          NULL,
          'observed',
          'visible',
          NULL,
          NULL
        FROM "VitreumAdminConversations" oldc
        JOIN "_legacy_conversation_map" m ON m."OldConversationId" = oldc."Id"
        LEFT JOIN LATERAL (
          SELECT a."Text", a."OccurredAt"
          FROM "VitreumAdminSocialActivities" a
          WHERE a."TenantId" = oldc."TenantId"
            AND a."Kind" = 0
            AND a."ResourceId" = oldc."PlatformCommentId"
            AND a."PlatformPostId" = oldc."PlatformPostId"
          ORDER BY a."OccurredAt"
          LIMIT 1
        ) act ON true
        WHERE oldc."Channel" = 'public_comment'
          AND oldc."PlatformCommentId" IS NOT NULL
          AND (act."Text" IS NOT NULL OR oldc."PendingAiRevision" IS NOT NULL)
          AND NOT EXISTS (
            SELECT 1 FROM "VitreumAdminMessages" msg
            WHERE msg."ConversationId" = oldc."Id" AND msg."TenantId" = oldc."TenantId");

        UPDATE "_legacy_native_messages" s
        SET "Sequence" = ranked."Sequence"
        FROM (
          SELECT "Id", row_number() OVER (PARTITION BY "RootId" ORDER BY "OccurredAt", "Id") AS "Sequence"
          FROM "_legacy_native_messages"
        ) ranked
        WHERE ranked."Id" = s."Id";

        INSERT INTO "VitreumConversationMessages" (
          "Id", "TenantId", "ConversationId", "Sequence", "SourceIdentity", "Actor",
          "AuthorIdentityNamespace", "AuthorNativeId", "Text", "Transcript", "OccurredAt", "RecordedAt",
          "ProviderThreadId", "ProviderMessageId", "PostId", "ParentProviderMessageId", "ReplyToMessageId",
          "ContentState", "Visibility", "SourceUpdatedAt", "ResultReferences")
        SELECT
          "Id", "TenantId", "RootId", "Sequence", "SourceIdentity", "Actor",
          "AuthorIdentityNamespace", "AuthorNativeId", "Text", "Transcript", "OccurredAt", "RecordedAt",
          "ProviderThreadId", "ProviderMessageId", "PostId", "ParentProviderMessageId", NULL,
          "ContentState", "Visibility", "SourceUpdatedAt", "ResultReferences"
        FROM "_legacy_native_messages";

        UPDATE "VitreumConversationMessages" m
        SET "Transcript" = COALESCE(m."Transcript", x."Transcription")
        FROM (
          SELECT DISTINCT ON (msg."Id") msg."Id", mm."Transcription"
          FROM "VitreumAdminMessages" msg
          JOIN "VitreumAdminMessageMedia" mm
            ON mm."TenantId" = msg."TenantId"
           AND mm."ConversationId" = msg."ConversationId"
           AND mm."ProviderMessageId" = msg."ProviderMessageId"
          WHERE mm."Transcription" IS NOT NULL AND btrim(mm."Transcription") <> ''
          ORDER BY msg."Id", mm."Ordinal"
        ) x
        WHERE m."Id" = x."Id";

        INSERT INTO "VitreumConversationMedia" (
          "Id", "TenantId", "MessageId", "Ordinal", "Kind", "ContentType", "Bytes",
          "ProviderAttachmentId", "SourceReference", "UnavailableReason")
        SELECT
          mm."Id", mm."TenantId", msg."Id", mm."Ordinal", mm."Kind", mm."ContentType", mm."Bytes",
          mm."ProviderAttachmentId", NULL, mm."UnavailableReason"
        FROM "VitreumAdminMessageMedia" mm
        JOIN "VitreumAdminMessages" msg
          ON msg."TenantId" = mm."TenantId"
         AND msg."ConversationId" = mm."ConversationId"
         AND msg."ProviderMessageId" = mm."ProviderMessageId"
        JOIN "_legacy_native_messages" s ON s."Id" = msg."Id";

        WITH agg AS (
          SELECT
            s."RootId",
            max(s."Sequence") AS "MaxSequence",
            max(s."RecordedAt") AS "MaxRecordedAt",
            max(s."RecordedAt") FILTER (WHERE s."Actor" = 'customer') AS "LastInboundAt",
            max(s."RecordedAt") FILTER (WHERE s."Actor" <> 'customer') AS "LastOutboundAt"
          FROM "_legacy_native_messages" s
          GROUP BY s."RootId"
        )
        UPDATE "VitreumConversations" c
        SET "Revision" = agg."MaxSequence",
            "LastInboundAt" = agg."LastInboundAt",
            "LastOutboundAt" = agg."LastOutboundAt",
            "UpdatedAt" = GREATEST(c."UpdatedAt", agg."MaxRecordedAt")
        FROM agg
        WHERE c."Id" = agg."RootId";

        CREATE TEMP TABLE "_legacy_pending" AS
        SELECT DISTINCT ON (m."RootId") m."RootId", s."Id" AS "SourceTurnId"
        FROM "_legacy_conversation_map" m
        JOIN "VitreumAdminConversations" oldc ON oldc."Id" = m."OldConversationId"
        JOIN "_legacy_native_messages" s
          ON s."OldConversationId" = oldc."Id"
         AND s."Actor" = 'customer'
         AND (oldc."PendingAiRevision" IS NULL OR s."ConversationRevision" <= oldc."PendingAiRevision")
        WHERE (oldc."PendingAiRevision" IS NOT NULL OR oldc."ProcessingAiRevision" IS NOT NULL)
          AND m."AutomationMode" = 'ai'
        ORDER BY m."RootId", s."ConversationRevision" DESC, s."OccurredAt" DESC, s."Id" DESC;

        UPDATE "VitreumConversations" c
        SET "Transient" = jsonb_build_object(
          'continuations', jsonb_build_array(
            jsonb_build_object('sourceTurnId', p."SourceTurnId", 'status', 'pending')))
        FROM "_legacy_pending" p
        WHERE c."Id" = p."RootId" AND c."AutomationMode" = 'ai';

        CREATE TEMP TABLE "_legacy_kb_roots" AS
        SELECT
          t."TenantId",
          t."OwnerId",
          md5('kb-chat:' || t."TenantId"::text || ':' || t."OwnerId"::text)::uuid AS "RootId",
          min(t."CreatedAt") AS "CreatedAt",
          max(t."CreatedAt") AS "UpdatedAt",
          max(t."Sequence") AS "Revision"
        FROM "MemoryTurn" t
        GROUP BY t."TenantId", t."OwnerId";

        INSERT INTO "VitreumConversations" (
          "Id", "TenantId", "OwnerUserId", "BindingId", "BindingGeneration", "Platform",
          "CounterpartyNamespace", "CounterpartyNativeId", "InteractionType", "Revision",
          "AutomationMode", "Transient", "CompactionSummary", "CompactedThroughSequence",
          "ProviderStandby", "ProviderControlChangedAt", "AutomationBlockedAt", "AutomationControlChangedAt",
          "LastInboundAt", "LastOutboundAt", "CreatedAt", "UpdatedAt")
        SELECT
          r."RootId", r."TenantId", r."OwnerId", NULL, NULL, 'internal',
          'vitreum', r."OwnerId"::text, 'kb_chat', r."Revision",
          'human', NULL, NULL, NULL,
          false, NULL, NULL, NULL,
          NULL, NULL, r."CreatedAt", r."UpdatedAt"
        FROM "_legacy_kb_roots" r;

        INSERT INTO "VitreumConversationMessages" (
          "Id", "TenantId", "ConversationId", "Sequence", "SourceIdentity", "Actor",
          "AuthorIdentityNamespace", "AuthorNativeId", "Text", "Transcript", "OccurredAt", "RecordedAt",
          "ProviderThreadId", "ProviderMessageId", "PostId", "ParentProviderMessageId", "ReplyToMessageId",
          "ContentState", "Visibility", "SourceUpdatedAt", "ResultReferences")
        SELECT
          md5('memory-message:' || t."TenantId"::text || ':' || t."OwnerId"::text || ':' || t."ClientMessageId"::text)::uuid,
          t."TenantId",
          r."RootId",
          t."Sequence" * 2 - 1,
          t."ClientMessageId"::text,
          'owner',
          'vitreum',
          t."OwnerId"::text,
          COALESCE(t."Text", ''),
          NULL,
          t."CreatedAt",
          t."CreatedAt",
          NULL, NULL, NULL, NULL, NULL,
          'observed', 'visible', NULL,
          CASE WHEN t."ErrorCode" IS NOT NULL
            THEN jsonb_build_object('errorCode', t."ErrorCode", 'memoryChanged', false)
            ELSE NULL
          END
        FROM "MemoryTurn" t
        JOIN "_legacy_kb_roots" r ON r."TenantId" = t."TenantId" AND r."OwnerId" = t."OwnerId";

        INSERT INTO "VitreumConversationMessages" (
          "Id", "TenantId", "ConversationId", "Sequence", "SourceIdentity", "Actor",
          "AuthorIdentityNamespace", "AuthorNativeId", "Text", "Transcript", "OccurredAt", "RecordedAt",
          "ProviderThreadId", "ProviderMessageId", "PostId", "ParentProviderMessageId", "ReplyToMessageId",
          "ContentState", "Visibility", "SourceUpdatedAt", "ResultReferences")
        SELECT
          md5('memory-reply:' || t."TenantId"::text || ':' || t."OwnerId"::text || ':' || t."ClientMessageId"::text)::uuid,
          t."TenantId",
          r."RootId",
          t."Sequence" * 2,
          t."ClientMessageId"::text || ':reply',
          'assistant',
          NULL,
          NULL,
          t."Reply",
          NULL,
          t."CreatedAt",
          t."CreatedAt",
          NULL, NULL, NULL, NULL,
          md5('memory-message:' || t."TenantId"::text || ':' || t."OwnerId"::text || ':' || t."ClientMessageId"::text)::uuid,
          'observed', 'visible', NULL,
          jsonb_build_object('memoryChanged', t."MemoryChanged")
        FROM "MemoryTurn" t
        JOIN "_legacy_kb_roots" r ON r."TenantId" = t."TenantId" AND r."OwnerId" = t."OwnerId"
        WHERE NULLIF(btrim(t."Reply"), '') IS NOT NULL;

        INSERT INTO "VitreumConversationMedia" (
          "Id", "TenantId", "MessageId", "Ordinal", "Kind", "ContentType", "Bytes",
          "ProviderAttachmentId", "SourceReference", "UnavailableReason")
        SELECT
          mm."MediaId",
          mm."TenantId",
          md5('memory-message:' || mm."TenantId"::text || ':' || mm."OwnerId"::text || ':' || mm."ClientMessageId"::text)::uuid,
          mm."Ordinal",
          'image',
          mm."ContentType",
          mm."Bytes",
          NULL, NULL, NULL
        FROM "MemoryMedia" mm;

        DO $retire_legacy_knowledge$
        BEGIN
          IF to_regclass('"MemoryVersion"') IS NOT NULL THEN
            ALTER TABLE "MemoryVersion" DROP CONSTRAINT IF EXISTS "FK_MemoryVersion_OriginTurn";
          END IF;
          IF to_regclass('"MemoryVersionImage"') IS NOT NULL THEN
            ALTER TABLE "MemoryVersionImage" DROP CONSTRAINT IF EXISTS "FK_MemoryVersionImage_Media";
          END IF;
        END
        $retire_legacy_knowledge$;
        DROP TABLE IF EXISTS "MemoryMedia";
        DROP TABLE IF EXISTS "MemoryTurn";
        DROP TABLE IF EXISTS "VitreumAdminMessageMedia";
        DROP TABLE IF EXISTS "VitreumAdminMessages";
        DROP TABLE IF EXISTS "VitreumAdminConversations";

        DROP TABLE IF EXISTS "_legacy_pending";
        DROP TABLE IF EXISTS "_legacy_native_messages";
        DROP TABLE IF EXISTS "_legacy_kb_roots";
        DROP TABLE IF EXISTS "_legacy_conversation_map";
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP TABLE IF EXISTS "VitreumConversationEffectLinks";
        DROP TABLE IF EXISTS "VitreumConversationMedia";
        DROP TABLE IF EXISTS "VitreumConversationMessages";
        DROP TABLE IF EXISTS "VitreumConversations";
        """);
}
