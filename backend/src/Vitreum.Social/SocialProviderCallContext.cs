namespace Vitreum.Social;
internal static class SocialProviderCallContext
{
    private static readonly AsyncLocal<Guid?> Tenant = new();
    private static readonly AsyncLocal<Guid?> ApiKey = new();
    private static readonly AsyncLocal<string?> SecretReference = new();
    private static readonly AsyncLocal<string?> Request = new();
    internal static string? RequestId { get => Request.Value; set => Request.Value = value; }
    internal static Guid? TenantId => Tenant.Value;
    internal static Guid? ApiKeyId => ApiKey.Value;
    internal static string? SecretKeyReference => SecretReference.Value;
    internal static IDisposable Enter(Guid tenant, Guid? apiKeyId = null, string? secretReference = null)
    {
        var oldTenant = Tenant.Value;
        var oldApiKey = ApiKey.Value;
        var oldSecretReference = SecretReference.Value;
        Tenant.Value = tenant;
        ApiKey.Value = apiKeyId;
        SecretReference.Value = secretReference;
        return new Scope(() =>
        {
            Tenant.Value = oldTenant;
            ApiKey.Value = oldApiKey;
            SecretReference.Value = oldSecretReference;
        });
    }
    private sealed class Scope(Action restore) : IDisposable { public void Dispose() => restore(); }
}
