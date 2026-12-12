namespace Vitreum.Social;
internal static class SocialProviderCallContext
{
    private static readonly AsyncLocal<Guid?> Tenant = new();
    private static readonly AsyncLocal<string?> Request = new();
    internal static string? RequestId { get => Request.Value; set => Request.Value = value; }
    internal static Guid? TenantId => Tenant.Value;
    internal static IDisposable Enter(Guid tenant) { var old = Tenant.Value; Tenant.Value = tenant; return new Scope(() => Tenant.Value = old); }
    private sealed class Scope(Action restore) : IDisposable { public void Dispose() => restore(); }
}
