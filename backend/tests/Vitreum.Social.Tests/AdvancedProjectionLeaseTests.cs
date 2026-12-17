using Vitreum.Identity;
using Xunit;

namespace Vitreum.Social.Tests;

public sealed class AdvancedProjectionLeaseTests
{
    [Fact]
    public void IndependentCustomerLeasesAuthorizeAndStopOnlyTheirOwnViewer()
    {
        var lease = new AdvancedProjectionLease();
        var first = new VitreumPrincipal(Guid.NewGuid(), Guid.NewGuid());
        var second = new VitreumPrincipal(Guid.NewGuid(), Guid.NewGuid());
        var firstSession = Guid.NewGuid();
        var secondSession = Guid.NewGuid();

        Assert.True(lease.Bind(first, firstSession, "/advanced-projection/first"));
        Assert.True(lease.Bind(second, secondSession, "/advanced-projection/second"));

        Assert.True(lease.Authorize(first, firstSession, "/advanced-projection/first"));
        Assert.True(lease.Authorize(first, firstSession, "/advanced-projection/first/resource/viewer.js"));
        Assert.False(lease.Authorize(first, firstSession, "/advanced-projection/second"));
        Assert.False(lease.Authorize(second, secondSession, "/advanced-projection/first"));
        Assert.True(lease.Authorize(second, secondSession, "/advanced-projection/second"));

        Assert.True(lease.CanStop(first, firstSession));
        Assert.False(lease.CanStop(first, Guid.NewGuid()));
        Assert.False(lease.CanStop(second, firstSession));

        lease.Revoke(first, firstSession);

        Assert.False(lease.Authorize(first, firstSession, "/advanced-projection/first"));
        Assert.True(lease.Authorize(second, secondSession, "/advanced-projection/second"));
        Assert.True(lease.CanStop(second, secondSession));
    }

    [Fact]
    public void RebindReplacesThePreviousPathForTheSamePrincipal()
    {
        var lease = new AdvancedProjectionLease();
        var principal = new VitreumPrincipal(Guid.NewGuid(), Guid.NewGuid());
        var session = Guid.NewGuid();

        Assert.True(lease.Bind(principal, session, "/advanced-projection/old"));
        Assert.True(lease.Bind(principal, session, "/advanced-projection/new"));

        Assert.False(lease.Authorize(principal, session, "/advanced-projection/old"));
        Assert.True(lease.Authorize(principal, session, "/advanced-projection/new"));
    }
}
