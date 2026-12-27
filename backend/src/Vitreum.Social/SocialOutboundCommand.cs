using Volo.Abp.Domain.Entities;
using Volo.Abp.MultiTenancy;
namespace Vitreum.Social;
internal sealed class SocialOutboundCommand : Entity<Guid>, IMultiTenant
{
    public Guid? TenantId { get; set; }
    public Guid? BindingId { get; set; }
    public long? BindingGeneration { get; set; }
    public string CommandIdentity { get; set; } = "";
    public string Operation { get; set; } = "";
    public string ProviderAccountId { get; set; } = "";
    public string IdempotencyKey { get; set; } = "";
    public string? AuthorizedCommand { get; set; }
    public string? ResultJson { get; set; }
    public string? Fingerprint { get; set; }
    public string? ProviderRequestId { get; set; }
    public string State { get; set; } = "pending";
    public string? ResourceId { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    internal static string Key(Guid tenant, string identity) => Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes($"{tenant:D}:{identity}")));
}
