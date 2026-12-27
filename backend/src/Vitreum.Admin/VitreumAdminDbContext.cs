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

    internal DbSet<Conversation> Conversations => Set<Conversation>();
    internal DbSet<ConversationMessage> ConversationMessages => Set<ConversationMessage>();
    internal DbSet<ConversationMedia> ConversationMedia => Set<ConversationMedia>();
    internal DbSet<ConversationEffectLink> ConversationEffectLinks => Set<ConversationEffectLink>();
    internal DbSet<ConversationPostObservation> ConversationPostObservations => Set<ConversationPostObservation>();
    internal DbSet<CalendarConnection> CalendarConnections => Set<CalendarConnection>();
    internal DbSet<CalendarOperation> CalendarOperations => Set<CalendarOperation>();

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
            entity.HasIndex(x => new { x.TenantId, x.AccountBindingId, x.PlatformPostId, x.ResourceId })
                .HasDatabaseName("IX_AdminSocialActivity_CommentLookup");
        });

        modelBuilder.Entity<Conversation>(entity =>
        {
            entity.ToTable("VitreumConversations", table =>
            {
                table.HasCheckConstraint(
                    "CK_VitreumConversations_Scope",
                    "(\"AutomationMode\" = 'quarantined' AND \"BindingId\" IS NULL AND \"BindingGeneration\" IS NULL AND \"InteractionType\" IN ('dm','comment')) OR " +
                    "(\"InteractionType\" = 'kb_chat' AND \"BindingId\" IS NULL AND \"BindingGeneration\" IS NULL) OR " +
                    "(\"InteractionType\" IN ('dm','comment') AND \"BindingId\" IS NOT NULL AND \"BindingGeneration\" IS NOT NULL)");
            });
            entity.ConfigureByConvention();
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TenantId).IsRequired();
            entity.Property(x => x.OwnerUserId).IsRequired();
            entity.Property(x => x.Platform).IsRequired();
            entity.Property(x => x.CounterpartyNamespace).IsRequired();
            entity.Property(x => x.CounterpartyNativeId).IsRequired();
            entity.Property(x => x.InteractionType).IsRequired();
            entity.Property(x => x.AutomationMode).IsRequired();
            entity.Property(x => x.Transient).HasColumnType("jsonb");
            entity.HasIndex(x => new { x.TenantId, x.OwnerUserId, x.InteractionType })
                .IsUnique()
                .HasFilter("\"InteractionType\" = 'kb_chat'")
                .HasDatabaseName("UX_VitreumConversations_KbOwner");
            entity.HasIndex(x => new
                {
                    x.TenantId,
                    x.OwnerUserId,
                    x.BindingId,
                    x.BindingGeneration,
                    x.Platform,
                    x.CounterpartyNamespace,
                    x.CounterpartyNativeId,
                    x.InteractionType
                })
                .IsUnique()
                .HasFilter("\"BindingId\" IS NOT NULL AND \"InteractionType\" IN ('dm','comment')")
                .HasDatabaseName("UX_VitreumConversations_NativeScope");
            entity.HasIndex(x => new { x.TenantId, x.BindingId, x.BindingGeneration })
                .HasDatabaseName("IX_VitreumConversations_Binding");
            entity.HasIndex(x => new { x.TenantId, x.OwnerUserId })
                .HasFilter("\"HandoffState\" = 'open'")
                .HasDatabaseName("IX_VitreumConversations_OpenHandoff");
        });

        modelBuilder.Entity<ConversationMessage>(entity =>
        {
            entity.ToTable("VitreumConversationMessages");
            entity.ConfigureByConvention();
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TenantId).IsRequired();
            entity.Property(x => x.Actor).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Text).IsRequired();
            entity.Property(x => x.ContentState).IsRequired();
            entity.Property(x => x.Visibility).IsRequired();
            entity.Property(x => x.ResultReferences).HasColumnType("jsonb");
            entity.HasIndex(x => new { x.TenantId, x.ConversationId, x.Sequence })
                .IsUnique()
                .HasDatabaseName("UX_VitreumConversationMessages_Sequence");
            entity.HasIndex(x => new { x.TenantId, x.ConversationId, x.SourceIdentity })
                .IsUnique()
                .HasDatabaseName("UX_VitreumConversationMessages_SourceIdentity");
            entity.HasIndex(x => new { x.TenantId, x.ProviderMessageId })
                .HasFilter("\"ProviderMessageId\" IS NOT NULL")
                .HasDatabaseName("IX_VitreumConversationMessages_ProviderMessage");
            entity.HasIndex(x => new { x.TenantId, x.ProviderThreadId })
                .HasFilter("\"ProviderThreadId\" IS NOT NULL")
                .HasDatabaseName("IX_VitreumConversationMessages_ProviderThread");
            entity.HasIndex(x => new { x.TenantId, x.PostId })
                .HasFilter("\"PostId\" IS NOT NULL")
                .HasDatabaseName("IX_VitreumConversationMessages_Post");
            entity.HasIndex(x => new { x.TenantId, x.ParentProviderMessageId })
                .HasFilter("\"ParentProviderMessageId\" IS NOT NULL")
                .HasDatabaseName("IX_VitreumConversationMessages_Parent");
            entity.HasIndex(x => new { x.ConversationId, x.OccurredAt, x.Id })
                .HasDatabaseName("IX_VitreumConversationMessages_Occurred");
            entity.HasOne<Conversation>()
                .WithMany()
                .HasForeignKey(x => x.ConversationId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ConversationMedia>(entity =>
        {
            entity.ToTable("VitreumConversationMedia");
            entity.ConfigureByConvention();
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TenantId).IsRequired();
            entity.Property(x => x.Kind).IsRequired();
            entity.Property(x => x.Bytes).HasColumnType("bytea");
            entity.HasIndex(x => new { x.TenantId, x.MessageId, x.Ordinal })
                .IsUnique()
                .HasDatabaseName("UX_VitreumConversationMedia_Ordinal");
            entity.HasOne<ConversationMessage>()
                .WithMany()
                .HasForeignKey(x => x.MessageId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ConversationEffectLink>(entity =>
        {
            entity.ToTable("VitreumConversationEffectLinks");
            entity.HasKey(x => new { x.MessageId, x.PartIndex });
            entity.Property(x => x.OperationId).IsRequired();
            entity.HasIndex(x => x.OperationId)
                .IsUnique()
                .HasDatabaseName("UX_VitreumConversationEffectLinks_Operation");
            entity.HasOne<ConversationMessage>()
                .WithMany()
                .HasForeignKey(x => x.MessageId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ConversationPostObservation>(entity =>
        {
            entity.ToTable("VitreumConversationPostObservations");
            entity.ConfigureByConvention();
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TenantId).IsRequired();
            entity.Property(x => x.Platform).IsRequired();
            entity.Property(x => x.PostId).IsRequired();
            entity.Property(x => x.SourceId).IsRequired();
            entity.Property(x => x.MediaJson).HasColumnType("jsonb");
            entity.HasIndex(x => new
                {
                    x.TenantId,
                    x.OwnerUserId,
                    x.BindingId,
                    x.BindingGeneration,
                    x.Platform,
                    x.PostId
                })
                .IsUnique()
                .HasDatabaseName("UX_VitreumConversationPostObservations_Scope");
        });

        modelBuilder.Entity<CalendarConnection>(entity =>
        {
            entity.ToTable("VitreumCalendarConnections");
            entity.ConfigureByConvention();
            entity.HasKey(x => new { x.TenantId, x.UserId });
            entity.Property(x => x.TenantId).IsRequired();
            entity.Property(x => x.GoogleSubject).IsRequired();
            entity.Property(x => x.GrantedScopes).HasColumnType("text[]");
            entity.HasIndex(x => new { x.TenantId, x.UserId })
                .HasDatabaseName("UX_VitreumCalendarConnections_User");
        });

        modelBuilder.Entity<CalendarOperation>(entity =>
        {
            entity.ToTable("VitreumCalendarOperations");
            entity.ConfigureByConvention();
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TenantId).IsRequired();
            entity.Property(x => x.OwnerUserId).IsRequired();
            entity.Property(x => x.Kind).IsRequired();
            entity.Property(x => x.AuthorizedCommand).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.State).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.OwnerUserId, x.SourceTurnId, x.StepIndex })
                .IsUnique()
                .HasFilter("\"SourceTurnId\" IS NOT NULL AND \"StepIndex\" IS NOT NULL")
                .HasDatabaseName("UX_VitreumCalendarOperations_TurnStep");
            entity.HasIndex(x => new { x.TenantId, x.OwnerUserId, x.EventId })
                .HasFilter("\"EventId\" IS NOT NULL")
                .HasDatabaseName("IX_VitreumCalendarOperations_Event");
            entity.HasIndex(x => new { x.TenantId, x.OwnerUserId, x.Kind })
                .HasDatabaseName("IX_VitreumCalendarOperations_Kind");
            entity.HasIndex(x => x.ParentOperationId)
                .HasFilter("\"ParentOperationId\" IS NOT NULL")
                .HasDatabaseName("IX_VitreumCalendarOperations_Parent");
            entity.HasIndex(x => new { x.TenantId, x.OriginConversationId })
                .HasFilter("\"OriginConversationId\" IS NOT NULL")
                .HasDatabaseName("IX_VitreumCalendarOperations_Origin");
        });

    }
}
