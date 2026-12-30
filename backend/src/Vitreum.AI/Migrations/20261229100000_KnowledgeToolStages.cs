using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Vitreum.AI.Migrations;

[DbContext(typeof(VitreumAiDbContext))]
[Migration("20261229100000_KnowledgeToolStages")]
internal sealed class KnowledgeToolStages : Migration
{
    private const string Previous = "request another page with requestMore=true and previousJudgments when needed";
    private const string Current = "call continue_memory_search with previousJudgments only when another page is materially needed";

    protected override void Up(MigrationBuilder migrationBuilder) => Replace(migrationBuilder, Previous, Current);

    protected override void Down(MigrationBuilder migrationBuilder) => Replace(migrationBuilder, Current, Previous);

    private static void Replace(MigrationBuilder migrationBuilder, string from, string to) =>
        migrationBuilder.Sql($$"""
            UPDATE "VitreumInstructionDefault"
            SET "Text" = replace("Text", $instruction${{from}}$instruction$, $instruction${{to}}$instruction$)
            WHERE "NodeKey" = 'knowledge.read';
            """);
}
