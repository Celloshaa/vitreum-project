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
    }
}
