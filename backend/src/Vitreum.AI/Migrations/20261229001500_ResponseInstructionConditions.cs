using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Vitreum.AI.Migrations;

[DbContext(typeof(VitreumAiDbContext))]
[Migration("20261229001500_ResponseInstructionConditions")]
internal sealed class ResponseInstructionConditions : Migration
{
    private const string Conditions = "Apply conditional channel/personalization instructions only when their stated conditions match the actual request. When the requested operation or reference is unclear, ask only for the missing meaning; do not start an unrelated business intake workflow or make unsupported claims about system capabilities.";

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql($$"""
            UPDATE "VitreumInstructionDefault"
            SET "Text" = "Text" || E'\n' || $instruction${{Conditions}}$instruction$
            WHERE "NodeKey" = 'conversation.response';
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql($$"""
            UPDATE "VitreumInstructionDefault"
            SET "Text" = replace("Text", E'\n' || $instruction${{Conditions}}$instruction$, '')
            WHERE "NodeKey" = 'conversation.response';
            """);
    }
}
