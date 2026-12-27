using Volo.Abp.Domain.Entities;
using Volo.Abp.MultiTenancy;
using Microsoft.AspNetCore.Http;

namespace Vitreum.Identity;

internal sealed class VitreumUser : Entity<Guid>, IMultiTenant
{
    private VitreumUser()
    {
    }

    internal VitreumUser(Guid id, Guid tenantId)
        : base(id)
    {
        TenantId = tenantId;
    }

    public Guid? TenantId { get; private set; }

    public string? Username { get; private set; }

    public string? PasswordHash { get; private set; }

    internal void SetCredentials(string username, string passwordHash)
    {
        Username = username;
        PasswordHash = passwordHash;
    }
}

internal sealed class ExternalIdentity : Entity<Guid>
{
    private ExternalIdentity()
    {
    }

    internal ExternalIdentity(
        Guid id,
        Guid userId,
        string provider,
        string subject,
        string? email,
        bool emailVerified,
        string? displayName)
        : base(id)
    {
        UserId = userId;
        Provider = provider;
        Subject = subject;
        UpdateProfile(email, emailVerified, displayName);
    }

    public Guid UserId { get; private set; }

    public string Provider { get; private set; } = string.Empty;

    public string Subject { get; private set; } = string.Empty;

    public string? Email { get; private set; }

    public bool EmailVerified { get; private set; }

    public string? DisplayName { get; private set; }

    internal void UpdateProfile(string? email, bool emailVerified, string? displayName)
    {
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        EmailVerified = emailVerified;
        DisplayName = string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim();
    }
}

internal sealed class ProductSession : Entity<Guid>
{
    private ProductSession()
    {
    }

    internal ProductSession(Guid id, Guid userId)
        : base(id)
    {
        UserId = userId;
    }

    public Guid UserId { get; private set; }
}

public readonly record struct VitreumPrincipal(Guid UserId, Guid TenantId);

public static class VitreumSessionCookie
{
    public const string Name = "vitreum_session";

    public static CookieOptions CreateOptions(bool secure) => new()
    {
        HttpOnly = true,
        Secure = secure,
        SameSite = SameSiteMode.Lax,
        IsEssential = true,
        Path = "/",
        Expires = DateTimeOffset.MaxValue
    };
}
