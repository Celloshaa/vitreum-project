using Vitreum.Identity;
using Xunit;

namespace Vitreum.Social.Tests;

public sealed class VitreumBrowserProjectionLeaseTests
{
    [Fact]
    public void IndependentCustomerLeasesAuthorizeOnlyTheirOwnProjection()
    {
        var lease = new VitreumBrowserProjectionLease();
        var first = new VitreumPrincipal(Guid.NewGuid(), Guid.NewGuid());
        var second = new VitreumPrincipal(Guid.NewGuid(), Guid.NewGuid());

        lease.Claim(first, "/vitreum-browser-projection/first");
        lease.Claim(second, "/vitreum-browser-projection/second");

        Assert.True(lease.Authorize(first, "/vitreum-browser-projection/first"));
        Assert.True(lease.Authorize(first, "/vitreum-browser-projection/first/resource/viewer.js"));
        Assert.False(lease.Authorize(first, "/vitreum-browser-projection/second"));
        Assert.False(lease.Authorize(second, "/vitreum-browser-projection/first"));
        Assert.True(lease.Authorize(second, "/vitreum-browser-projection/second"));
    }

    [Fact]
    public void ClaimReplacesThePreviousPathForTheSamePrincipal()
    {
        var lease = new VitreumBrowserProjectionLease();
        var principal = new VitreumPrincipal(Guid.NewGuid(), Guid.NewGuid());

        lease.Claim(principal, "/vitreum-browser-projection/old");
        lease.Claim(principal, "/vitreum-browser-projection/new");

        Assert.False(lease.Authorize(principal, "/vitreum-browser-projection/old"));
        Assert.True(lease.Authorize(principal, "/vitreum-browser-projection/new"));
    }

    [Fact]
    public void RepeatedClaimsAreIdempotentAcrossTabsAndSessions()
    {
        var lease = new VitreumBrowserProjectionLease();
        var principal = new VitreumPrincipal(Guid.NewGuid(), Guid.NewGuid());
        const string path = "/vitreum-browser-projection/shared";

        lease.Claim(principal, path);
        lease.Claim(principal, path);

        Assert.True(lease.Authorize(principal, path));
    }

    [Fact]
    public void PrefixAuthorizationRejectsPartialPathSegments()
    {
        var lease = new VitreumBrowserProjectionLease();
        var principal = new VitreumPrincipal(Guid.NewGuid(), Guid.NewGuid());
        const string path = "/vitreum-browser-projection/shared";

        lease.Claim(principal, path);

        Assert.True(lease.Authorize(principal, path));
        Assert.True(lease.Authorize(principal, $"{path}/resource/viewer.js"));
        Assert.False(lease.Authorize(principal, $"{path}-other"));
    }

    [Fact]
    public void RevokeAndInactiveClearRemoveOnlyThatPrincipalsProjection()
    {
        var lease = new VitreumBrowserProjectionLease();
        var first = new VitreumPrincipal(Guid.NewGuid(), Guid.NewGuid());
        var second = new VitreumPrincipal(Guid.NewGuid(), Guid.NewGuid());
        const string firstPath = "/vitreum-browser-projection/first";
        const string secondPath = "/vitreum-browser-projection/second";

        lease.Claim(first, firstPath);
        lease.Claim(second, secondPath);
        lease.Revoke(first);

        Assert.False(lease.Authorize(first, firstPath));
        Assert.True(lease.Authorize(second, secondPath));

        lease.Claim(first, firstPath);
        lease.ClearInactive(first);

        Assert.False(lease.Authorize(first, firstPath));
        Assert.True(lease.Authorize(second, secondPath));
    }
}
