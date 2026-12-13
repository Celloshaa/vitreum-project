using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Vitreum.AI.Migrations;

[DbContext(typeof(VitreumAiDbContext))]
[Migration("20261213190000_AddAiUsageLedger")]
internal sealed class AddAiUsageLedger : Migration
{
    private static readonly string[] TenantStartedAtColumns = ["TenantId", "StartedAt"];
    private static readonly string[] UserStartedAtColumns = ["VitreumUserId", "StartedAt"];
    private static readonly string[] FlowStartedAtColumns = ["Flow", "StartedAt"];
    private static readonly string[] StatusStartedAtColumns = ["Status", "StartedAt"];

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "VitreumAiUsageLedger",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                VitreumUserId = table.Column<Guid>(type: "uuid", nullable: true),
                ActorKind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Flow = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ResourceId = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                LogicalModel = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                CorrelationId = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                Modality = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                ExecutionSource = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                ProviderInvoked = table.Column<bool>(type: "boolean", nullable: true),
                Provider = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                ProviderModel = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                ProviderRequestId = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                VstInputUnits = table.Column<long>(type: "bigint", nullable: true),
                VstOutputUnits = table.Column<long>(type: "bigint", nullable: true),
                VstTotalUnits = table.Column<long>(type: "bigint", nullable: true),
                AudioInputMilliseconds = table.Column<long>(type: "bigint", nullable: true),
                ProviderInputTokens = table.Column<long>(type: "bigint", nullable: true),
                ProviderOutputTokens = table.Column<long>(type: "bigint", nullable: true),
                ProviderTotalTokens = table.Column<long>(type: "bigint", nullable: true),
                ProviderCachedInputTokens = table.Column<long>(type: "bigint", nullable: true),
                ProviderReasoningTokens = table.Column<long>(type: "bigint", nullable: true),
                ProviderInputAudioTokens = table.Column<long>(type: "bigint", nullable: true),
                ProviderOutputAudioTokens = table.Column<long>(type: "bigint", nullable: true),
                ProviderCost = table.Column<decimal>(type: "numeric(20,8)", precision: 20, scale: 8, nullable: true),
                CacheHitCount = table.Column<int>(type: "integer", nullable: false),
                CacheMissCount = table.Column<int>(type: "integer", nullable: false),
                CacheKeyHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                MeterVersion = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                FailureCode = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true)
            },
            constraints: table => table.PrimaryKey("PK_VitreumAiUsageLedger", item => item.Id));

        migrationBuilder.CreateIndex("IX_VitreumAiUsageLedger_StartedAt", "VitreumAiUsageLedger", "StartedAt");
        migrationBuilder.CreateIndex("IX_VitreumAiUsageLedger_TenantId_StartedAt", "VitreumAiUsageLedger", TenantStartedAtColumns);
        migrationBuilder.CreateIndex("IX_VitreumAiUsageLedger_VitreumUserId_StartedAt", "VitreumAiUsageLedger", UserStartedAtColumns);
        migrationBuilder.CreateIndex("IX_VitreumAiUsageLedger_Flow_StartedAt", "VitreumAiUsageLedger", FlowStartedAtColumns);
        migrationBuilder.CreateIndex("IX_VitreumAiUsageLedger_Status_StartedAt", "VitreumAiUsageLedger", StatusStartedAtColumns);
    }

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable(name: "VitreumAiUsageLedger");
}
