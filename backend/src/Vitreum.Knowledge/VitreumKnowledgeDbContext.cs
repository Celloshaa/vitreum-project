using Microsoft.EntityFrameworkCore;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.Modeling;

namespace Vitreum.Knowledge;

[ConnectionStringName("Default")]
public sealed class VitreumKnowledgeDbContext : AbpDbContext<VitreumKnowledgeDbContext>
{
    public VitreumKnowledgeDbContext(DbContextOptions<VitreumKnowledgeDbContext> options)
        : base(options)
    {
    }

    internal DbSet<BusinessKnowledgeItem> Items => Set<BusinessKnowledgeItem>();
    internal DbSet<BusinessMemoryState> MemoryStates => Set<BusinessMemoryState>();
    internal DbSet<BusinessMemoryTurn> MemoryTurns => Set<BusinessMemoryTurn>();
    internal DbSet<BusinessMemoryMedia> MemoryMedia => Set<BusinessMemoryMedia>();
    internal DbSet<BusinessMemoryItem> MemoryItems => Set<BusinessMemoryItem>();
    internal DbSet<BusinessMemoryVersion> MemoryVersions => Set<BusinessMemoryVersion>();
    internal DbSet<BusinessMemoryVersionImage> MemoryVersionImages => Set<BusinessMemoryVersionImage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<BusinessKnowledgeItem>(entity =>
        {
            entity.ToTable("VitreumBusinessKnowledge");
            entity.ConfigureByConvention();
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TenantId).IsRequired();
            entity.Property(x => x.KnowledgeKey).HasMaxLength(256).IsRequired();
            entity.Property(x => x.Kind).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Content).IsRequired();
            entity.Property(x => x.SourceName).HasMaxLength(512).IsRequired();
            entity.Property(x => x.SourceUri).HasMaxLength(2048);
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.KnowledgeKey, x.Version })
                .IsUnique()
                .HasDatabaseName("IX_BusinessKnowledge_Version");
            entity.HasIndex(x => new { x.TenantId, x.Status, x.EffectiveFrom, x.EffectiveUntil })
                .HasDatabaseName("IX_BusinessKnowledge_Effective");
        });

        modelBuilder.Entity<BusinessMemoryState>(entity =>
        {
            entity.HasKey(x => x.TenantId);
            entity.Property(x => x.Style).HasMaxLength(16).IsRequired();
            entity.ToTable("MemoryState", table =>
            {
                table.HasCheckConstraint("CK_MemoryState_Revision", "\"Revision\" >= 0");
                table.HasCheckConstraint(
                    "CK_MemoryState_Style", "\"Style\" IN ('match','formal','casual','concise')");
            });
        });

        modelBuilder.Entity<BusinessMemoryTurn>(entity =>
        {
            entity.HasKey(x => new { x.TenantId, x.OwnerId, x.ClientMessageId });
            entity.HasIndex(x => new { x.TenantId, x.OwnerId, x.Sequence })
                .IsUnique()
                .HasDatabaseName("IX_MemoryTurn_Sequence");
            entity.ToTable("MemoryTurn", table =>
            {
                table.HasCheckConstraint("CK_MemoryTurn_Sequence", "\"Sequence\" > 0");
                table.HasCheckConstraint(
                    "CK_MemoryTurn_Terminal",
                    "((NULLIF(BTRIM(\"Reply\"), '') IS NOT NULL AND \"ErrorCode\" IS NULL) OR " +
                    "(\"Reply\" IS NULL AND NULLIF(BTRIM(\"ErrorCode\"), '') IS NOT NULL))");
                table.HasCheckConstraint(
                    "CK_MemoryTurn_ErrorNoMutation",
                    "NOT (\"MemoryChanged\" AND \"ErrorCode\" IS NOT NULL)");
            });
        });

        modelBuilder.Entity<BusinessMemoryMedia>(entity =>
        {
            entity.HasKey(x => new { x.TenantId, x.MediaId });
            entity.HasIndex(x => new { x.TenantId, x.OwnerId, x.ClientMessageId, x.Ordinal })
                .IsUnique()
                .HasDatabaseName("IX_MemoryMedia_TurnOrdinal");
            entity.ToTable("MemoryMedia", table => table.HasCheckConstraint(
                "CK_MemoryMedia_Ordinal", "\"Ordinal\" >= 0"));
        });

        modelBuilder.Entity<BusinessMemoryItem>(entity =>
        {
            entity.ToTable("MemoryItem");
            entity.HasKey(x => new { x.TenantId, x.ItemId });
            entity.HasIndex(x => new { x.TenantId, x.UpdatedAt, x.ItemId })
                .HasDatabaseName("IX_MemoryItem_ActiveList")
                .HasFilter("\"CurrentVersionId\" IS NOT NULL");
            entity.HasOne<BusinessMemoryVersion>()
                .WithMany()
                .HasForeignKey(x => new { x.TenantId, x.ItemId, x.CurrentVersionId })
                .HasPrincipalKey(x => new { x.TenantId, x.ItemId, x.VersionId })
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<BusinessMemoryVersion>(entity =>
        {
            entity.HasKey(x => new { x.TenantId, x.ItemId, x.VersionId });
            entity.HasIndex(x => new { x.TenantId, x.VersionId })
                .IsUnique()
                .HasDatabaseName("IX_MemoryVersion_Version");
            entity.HasIndex(x => new { x.TenantId, x.ItemId, x.VersionNo })
                .IsUnique()
                .HasDatabaseName("IX_MemoryVersion_ItemVersion");
            entity.ToTable("MemoryVersion", table =>
            {
                table.HasCheckConstraint("CK_MemoryVersion_VersionNo", "\"VersionNo\" > 0");
                table.HasCheckConstraint(
                    "CK_MemoryVersion_Origin",
                    "(\"OriginOwnerId\" IS NULL) = (\"OriginClientMessageId\" IS NULL)");
            });
        });

        modelBuilder.Entity<BusinessMemoryVersionImage>(entity =>
        {
            entity.ToTable("MemoryVersionImage");
            entity.HasKey(x => new { x.TenantId, x.ItemId, x.VersionId, x.MediaId });
            entity.HasIndex(x => new { x.TenantId, x.VersionId })
                .HasDatabaseName("IX_MemoryVersionImage_Version");
        });
    }
}
