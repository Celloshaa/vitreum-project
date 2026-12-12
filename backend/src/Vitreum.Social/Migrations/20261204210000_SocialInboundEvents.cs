using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Vitreum.Social.Migrations;

[DbContext(typeof(VitreumSocialDbContext))]
[Migration("20261204210000_SocialInboundEvents")]
internal sealed class SocialInboundEvents : Migration
{
    private static readonly string[] ProviderEventIdentityColumns = ["Provider", "ProviderEventId"];

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "VitreumSocialInboundEvents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                Provider = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                ProviderEventId = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                EventType = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ProviderAccountId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ConversationId = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                ProviderMessageId = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                SenderId = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                Text = table.Column<string>(type: "text", nullable: true),
                ObservedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                PayloadSha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                PayloadJson = table.Column<string>(type: "jsonb", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VitreumSocialInboundEvents", item => item.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_VitreumSocialInboundEvents_Provider_ProviderEventId",
            table: "VitreumSocialInboundEvents",
            columns: ProviderEventIdentityColumns,
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_VitreumSocialInboundEvents_TenantId",
            table: "VitreumSocialInboundEvents",
            column: "TenantId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "VitreumSocialInboundEvents");
    }
}
