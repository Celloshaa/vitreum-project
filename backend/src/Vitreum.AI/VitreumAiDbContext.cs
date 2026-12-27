using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using System.Text.Json;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.Modeling;

namespace Vitreum.AI;

[ConnectionStringName("Default")]
public sealed class VitreumAiDbContext : AbpDbContext<VitreumAiDbContext>
{
    public VitreumAiDbContext(DbContextOptions<VitreumAiDbContext> options) : base(options) { }

    internal DbSet<AiUsageLedger> UsageLedger => Set<AiUsageLedger>();
    internal DbSet<InstructionDefault> InstructionDefaults => Set<InstructionDefault>();
    internal DbSet<ToneDefault> ToneDefaults => Set<ToneDefault>();
    internal DbSet<UserToneInstruction> UserToneInstructions => Set<UserToneInstruction>();
    internal DbSet<Personalization> Personalizations => Set<Personalization>();
    internal DbSet<UserNodeInstruction> UserNodeInstructions => Set<UserNodeInstruction>();
    internal DbSet<OperatorSetting> OperatorSettings => Set<OperatorSetting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AiUsageLedger>(entity =>
        {
            entity.ToTable("VitreumAiUsageLedger");
            entity.ConfigureByConvention();
            entity.HasKey(item => item.Id);
            entity.Property(item => item.ActorKind).HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.Property(item => item.Flow).HasMaxLength(128).IsRequired();
            entity.Property(item => item.ResourceId).HasMaxLength(256);
            entity.Property(item => item.LogicalModel).HasMaxLength(128).IsRequired();
            entity.Property(item => item.CorrelationId).HasMaxLength(256);
            entity.Property(item => item.Modality).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(item => item.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(item => item.ExecutionSource).HasConversion<string>().HasMaxLength(32);
            entity.Property(item => item.Provider).HasMaxLength(64);
            entity.Property(item => item.ProviderModel).HasMaxLength(256);
            entity.Property(item => item.ProviderRequestId).HasMaxLength(256);
            entity.Property(item => item.ProviderCost).HasPrecision(20, 8);
            entity.Property(item => item.CacheKeyHash).HasMaxLength(64);
            entity.Property(item => item.MeterVersion).HasMaxLength(32).IsRequired();
            entity.Property(item => item.FailureCode).HasMaxLength(128);
            entity.HasIndex(item => item.StartedAt);
            entity.HasIndex(item => new { item.TenantId, item.StartedAt });
            entity.HasIndex(item => new { item.VitreumUserId, item.StartedAt });
            entity.HasIndex(item => new { item.Flow, item.StartedAt });
            entity.HasIndex(item => new { item.Status, item.StartedAt });
        });

        modelBuilder.Entity<InstructionDefault>(entity =>
        {
            entity.ToTable("VitreumInstructionDefault");
            entity.HasKey(item => item.NodeKey);
            entity.Property(item => item.NodeKey).HasMaxLength(128).ValueGeneratedNever();
            entity.Property(item => item.DisplayNameFa).HasMaxLength(128).IsRequired();
            entity.Property(item => item.Text).IsRequired();
        });

        modelBuilder.Entity<ToneDefault>(entity =>
        {
            entity.ToTable("VitreumToneDefault");
            entity.HasKey(item => item.ToneKey);
            entity.Property(item => item.ToneKey).HasMaxLength(64).ValueGeneratedNever();
            entity.Property(item => item.DisplayNameFa).HasMaxLength(128).IsRequired();
            entity.Property(item => item.Text).IsRequired();
        });

        modelBuilder.Entity<UserToneInstruction>(entity =>
        {
            entity.ToTable("VitreumUserToneInstruction");
            entity.HasKey(item => new { item.TenantId, item.UserId, item.ToneKey });
            entity.Property(item => item.ToneKey).HasMaxLength(64).IsRequired();
            entity.Property(item => item.Text).IsRequired();
        });

        modelBuilder.Entity<Personalization>(entity =>
        {
            entity.ToTable("VitreumPersonalization");
            entity.HasKey(item => new { item.TenantId, item.UserId });
            entity.Property(item => item.ResponseInstruction);
            entity.Property(item => item.ToneKey).HasMaxLength(64);
            entity.Property(item => item.Channels)
                .HasColumnName("Channels")
                .HasColumnType("jsonb")
                .HasConversion(
                    value => SerializeChannels(value),
                    value => DeserializeChannels(value),
                    new ValueComparer<List<PersonalizationChannel>>(
                        (left, right) => SerializeChannels(left) == SerializeChannels(right),
                        value => StringComparer.Ordinal.GetHashCode(SerializeChannels(value)),
                        value => DeserializeChannels(SerializeChannels(value))));
        });

        modelBuilder.Entity<UserNodeInstruction>(entity =>
        {
            entity.ToTable("VitreumUserNodeInstruction");
            entity.HasKey(item => new { item.TenantId, item.UserId, item.NodeKey });
            entity.Property(item => item.NodeKey).HasMaxLength(128).IsRequired();
            entity.Property(item => item.Text).IsRequired();
        });

        modelBuilder.Entity<OperatorSetting>(entity =>
        {
            entity.ToTable("VitreumOperatorSetting");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Id).ValueGeneratedNever();
            entity.Property(item => item.Key).HasMaxLength(128).IsRequired();
            entity.Property(item => item.Value).IsRequired();
            entity.HasIndex(item => new { item.Key, item.UserId }).IsUnique();
        });
    }

    private static string SerializeChannels(List<PersonalizationChannel>? channels) =>
        JsonSerializer.Serialize(channels ?? [], PersonalizationJson.Options);

    private static List<PersonalizationChannel> DeserializeChannels(string value) =>
        string.IsNullOrWhiteSpace(value)
            ? []
            : JsonSerializer.Deserialize<List<PersonalizationChannel>>(value, PersonalizationJson.Options) ?? [];
}
