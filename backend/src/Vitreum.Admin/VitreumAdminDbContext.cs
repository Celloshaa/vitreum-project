using Microsoft.EntityFrameworkCore;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.Modeling;

namespace Vitreum.Admin;

[ConnectionStringName("Default")]
public sealed class VitreumAdminDbContext : AbpDbContext<VitreumAdminDbContext>
{
    public VitreumAdminDbContext(DbContextOptions<VitreumAdminDbContext> options)
        : base(options)
    {
    }

    internal DbSet<AdminCustomer> Customers => Set<AdminCustomer>();
    internal DbSet<AdminConversation> Conversations => Set<AdminConversation>();
    internal DbSet<AdminMessage> Messages => Set<AdminMessage>();
    internal DbSet<RelationshipFact> RelationshipFacts => Set<RelationshipFact>();
    internal DbSet<AdminFollowUp> FollowUps => Set<AdminFollowUp>();

    internal DbSet<AdminSocialActivity> SocialActivities => Set<AdminSocialActivity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AdminSocialActivity>(entity =>
        {
            entity.ToTable("VitreumAdminSocialActivities");
            entity.ConfigureByConvention();
            entity.Property(x => x.TenantId).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.DeliveryId }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.CustomerId, x.OccurredAt });
        });

        modelBuilder.Entity<AdminCustomer>(entity =>
        {
            entity.ToTable("VitreumAdminCustomers");
            entity.ConfigureByConvention();
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TenantId).IsRequired();
            entity.Property(x => x.Provider).HasMaxLength(32).IsRequired();
            entity.Property(x => x.ProviderCustomerId).HasMaxLength(256).IsRequired();
            entity.Property(x => x.Username).HasMaxLength(256);
            entity.Property(x => x.DisplayName).HasMaxLength(512);
            entity.Property(x => x.LifecycleState).HasMaxLength(32).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.Provider, x.ProviderCustomerId })
                .IsUnique()
                .HasDatabaseName("IX_AdminCustomer_ProviderIdentity");
            entity.HasIndex(x => new { x.TenantId, x.NextFollowUpAt });
        });

        modelBuilder.Entity<AdminConversation>(entity =>
        {
            entity.ToTable("VitreumAdminConversations");
            entity.ConfigureByConvention();
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TenantId).IsRequired();
            entity.Property(x => x.ProviderConversationId).HasMaxLength(256).IsRequired();
            entity.Property(x => x.Ownership).HasMaxLength(32).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.ProviderConversationId })
                .IsUnique()
                .HasDatabaseName("IX_AdminConversation_ProviderIdentity");
            entity.HasIndex(x => new { x.PendingAiRevision, x.NextAiAttemptAt, x.AiLeaseUntil })
                .HasDatabaseName("IX_AdminConversation_AiQueue");
            entity.HasIndex(x => new { x.TenantId, x.CustomerId, x.UpdatedAt });
        });

        modelBuilder.Entity<AdminMessage>(entity =>
        {
            entity.ToTable("VitreumAdminMessages");
            entity.ConfigureByConvention();
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TenantId).IsRequired();
            entity.Property(x => x.ProviderMessageId).HasMaxLength(256);
            entity.Property(x => x.ProviderEventId).HasMaxLength(256);
            entity.Property(x => x.CommandIdentity).HasMaxLength(256);
            entity.Property(x => x.Direction).HasMaxLength(16).IsRequired();
            entity.Property(x => x.Actor).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Text).IsRequired();
            entity.Property(x => x.Source).HasMaxLength(32).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.ProviderMessageId })
                .IsUnique()
                .HasDatabaseName("IX_AdminMessage_ProviderMessage");
            entity.HasIndex(x => new { x.TenantId, x.CommandIdentity })
                .IsUnique()
                .HasDatabaseName("IX_AdminMessage_CommandIdentity");
            entity.HasIndex(x => new { x.TenantId, x.ConversationId, x.ConversationRevision });
            entity.HasIndex(x => new { x.TenantId, x.ConversationId, x.OccurredAt });
            entity.HasIndex(x => new { x.TenantId, x.CustomerId, x.OccurredAt });
        });

        modelBuilder.Entity<RelationshipFact>(entity =>
        {
            entity.ToTable("VitreumAdminRelationshipFacts");
            entity.ConfigureByConvention();
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TenantId).IsRequired();
            entity.Property(x => x.FactKey).HasMaxLength(256).IsRequired();
            entity.Property(x => x.FactValue).IsRequired();
            entity.Property(x => x.Source).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.CustomerId, x.FactKey, x.Version })
                .IsUnique()
                .HasDatabaseName("IX_RelationshipFact_Version");
            entity.HasIndex(x => new { x.TenantId, x.CustomerId, x.FactKey, x.Status });
        });

        modelBuilder.Entity<AdminFollowUp>(entity =>
        {
            entity.ToTable("VitreumAdminFollowUps");
            entity.ConfigureByConvention();
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TenantId).IsRequired();
            entity.Property(x => x.IdempotencyKey).HasMaxLength(256).IsRequired();
            entity.Property(x => x.Reason).HasMaxLength(1024).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey })
                .IsUnique()
                .HasDatabaseName("IX_AdminFollowUp_Idempotency");
            entity.HasIndex(x => new { x.TenantId, x.Status, x.DueAt });
        });
    }
}
