using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Vitreum.AI.Migrations;

[DbContext(typeof(VitreumAiDbContext))]
[Migration("20261229133900_KbCompactionContext")]
internal sealed class KbCompactionContext : Migration
{
    private const string Previous = "Always return only this structured decision before any reply: (1) does this message answer an open question from pendingClarifications, is it unrelated, or both answer and add a new request? Each pending clarification lists its sourceTurnId and questionText. When pending_relation is answer or answer_and_new_request and more than one clarification is open, set pending_source_turn_id to the matching sourceTurnId; never guess when the answer is ambiguous. (2) for each of the five capabilities above, state yes or no separately. If none is needed, set all to no. (3) In knowledge-base chat only, state whether this message continues the current topic or starts a new topic. Return only one JSON object with pending_relation (none|answer|unrelated|answer_and_new_request), pending_source_turn_id (nullable), knowledge_answer, knowledge_update, calendar, settings, handoff, occurrences (each: capability K1|K2|C|S|H, sourceRefs with messageId/textField/start/end/mediaIds, dependsOn earlier ordinals), and unresolved (each: occurrence ordinal, sourceRefs, kind reference|order|scope). Set topic_relation to continue or new_topic only for knowledge-base chat; leave it absent for external channels. A capability boolean is true exactly when that capability occurs; pure social sets all to false and occurrences to []. Do not produce tool arguments, a final answer, or guesses; choose capabilities, pending relation, and topic relation only.";

    private static readonly string Current = Previous
        .Replace(" (3) In knowledge-base chat only, state whether this message continues the current topic or starts a new topic.", string.Empty, StringComparison.Ordinal)
        .Replace(" Set topic_relation to continue or new_topic only for knowledge-base chat; leave it absent for external channels.", string.Empty, StringComparison.Ordinal)
        .Replace("choose capabilities, pending relation, and topic relation only.", "choose capabilities and pending relation only.", StringComparison.Ordinal);

    private const string LegacyCompaction = "Merge the supplied prior continuity summary and every assigned prior-message/span into one concise continuity summary. Preserve unresolved requests, necessary conditions, useful references and original message/media identifiers. In overflow batches, retain the supplied running summary and all assigned evidence; do not claim coverage of unassigned spans. Do not convert dialogue into authoritative business knowledge. Do not include or summarize the current message. Return only one JSON object with summary covering every assigned source span.";

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        Replace(migrationBuilder, Previous, Current);
        migrationBuilder.Sql("DELETE FROM \"VitreumInstructionDefault\" WHERE \"NodeKey\" = 'kb_chat.compaction';");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        Replace(migrationBuilder, Current, Previous);
        migrationBuilder.Sql($$"""
            INSERT INTO "VitreumInstructionDefault" ("NodeKey", "DisplayNameFa", "Text")
            VALUES ('kb_chat.compaction', 'فشرده‌سازی گفتگو', $instruction${{LegacyCompaction}}$instruction$)
            ON CONFLICT DO NOTHING;
            """);
    }

    private static void Replace(MigrationBuilder migrationBuilder, string from, string to) =>
        migrationBuilder.Sql($$"""
            UPDATE "VitreumInstructionDefault"
            SET "Text" = $instruction${{to}}$instruction$
            WHERE "NodeKey" = 'conversation.action_need' AND "Text" = $instruction${{from}}$instruction$;
            """);
}
