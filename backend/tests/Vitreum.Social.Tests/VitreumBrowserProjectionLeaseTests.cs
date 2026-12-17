using Vitreum.Identity;
using Xunit;

namespace Vitreum.Social.Tests;

public sealed class VitreumBrowserProjectionLeaseTests
{
    [Fact]
    public void IndependentCustomerLeasesAuthorizeAndStopOnlyTheirOwnViewer()
    {
        var lease = new VitreumBrowserProjectionLease();
        var first = new VitreumPrincipal(Guid.NewGuid(), Guid.NewGuid());
        var second = new VitreumPrincipal(Guid.NewGuid(), Guid.NewGuid());
        var firstSession = Guid.NewGuid();
        var secondSession = Guid.NewGuid();

        Assert.True(lease.Bind(first, firstSession, "/vitreum-browser-projection/first"));
        Assert.True(lease.Bind(second, secondSession, "/vitreum-browser-projection/second"));

        Assert.True(lease.Authorize(first, firstSession, "/vitreum-browser-projection/first"));
        Assert.True(lease.Authorize(first, firstSession, "/vitreum-browser-projection/first/resource/viewer.js"));
        Assert.False(lease.Authorize(first, firstSession, "/vitreum-browser-projection/second"));
        Assert.False(lease.Authorize(second, secondSession, "/vitreum-browser-projection/first"));
        Assert.True(lease.Authorize(second, secondSession, "/vitreum-browser-projection/second"));

        Assert.True(lease.CanStop(first, firstSession));
        Assert.False(lease.CanStop(first, Guid.NewGuid()));
        Assert.False(lease.CanStop(second, firstSession));

        lease.Revoke(first, firstSession);

        Assert.False(lease.Authorize(first, firstSession, "/vitreum-browser-projection/first"));
        Assert.True(lease.Authorize(second, secondSession, "/vitreum-browser-projection/second"));
        Assert.True(lease.CanStop(second, secondSession));
    }

    [Fact]
    public void RebindReplacesThePreviousPathForTheSamePrincipal()
    {
        var lease = new VitreumBrowserProjectionLease();
        var principal = new VitreumPrincipal(Guid.NewGuid(), Guid.NewGuid());
        var session = Guid.NewGuid();

        Assert.True(lease.Bind(principal, session, "/vitreum-browser-projection/old"));
        Assert.True(lease.Bind(principal, session, "/vitreum-browser-projection/new"));

        Assert.False(lease.Authorize(principal, session, "/vitreum-browser-projection/old"));
        Assert.True(lease.Authorize(principal, session, "/vitreum-browser-projection/new"));
    }
}
