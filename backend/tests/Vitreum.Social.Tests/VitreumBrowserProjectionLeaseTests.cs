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

    [Fact]
    public void ReservationPreventsAnotherSessionFromStartingOrStopping()
    {
        var lease = new VitreumBrowserProjectionLease();
        var principal = new VitreumPrincipal(Guid.NewGuid(), Guid.NewGuid());
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        Assert.True(lease.Reserve(principal, first));
        Assert.False(lease.Reserve(principal, second));
        Assert.False(lease.CanStop(principal, second));
        Assert.True(lease.CanStop(principal, first));
        Assert.True(lease.BindReserved(principal, first, "/vitreum-browser-projection/first"));

        Assert.False(lease.Reserve(principal, second));
        Assert.False(lease.BindReserved(principal, second, "/vitreum-browser-projection/second"));
        Assert.True(lease.Authorize(principal, first, "/vitreum-browser-projection/first"));
    }

    [Fact]
    public void FailedStartReservationCanBeReleasedAndStoppedByTheSameSession()
    {
        var lease = new VitreumBrowserProjectionLease();
        var principal = new VitreumPrincipal(Guid.NewGuid(), Guid.NewGuid());
        var session = Guid.NewGuid();

        Assert.True(lease.Reserve(principal, session));
        lease.ReleaseReservation(principal, session);

        Assert.True(lease.Reserve(principal, Guid.NewGuid()));
    }

    [Fact]
    public void StatusClaimRecoversAnUnleasedActiveViewerForTheCurrentSession()
    {
        var lease = new VitreumBrowserProjectionLease();
        var principal = new VitreumPrincipal(Guid.NewGuid(), Guid.NewGuid());
        var session = Guid.NewGuid();
        const string path = "/vitreum-browser-projection/recovered";

        Assert.True(lease.Claim(principal, session, path));
        Assert.True(lease.Authorize(principal, session, path));
        Assert.True(lease.CanStop(principal, session));
        Assert.False(lease.Claim(principal, Guid.NewGuid(), path));
    }

    [Fact]
    public void StatusClaimDoesNotStealAnotherSessionsLeaseOrPendingReservation()
    {
        var lease = new VitreumBrowserProjectionLease();
        var principal = new VitreumPrincipal(Guid.NewGuid(), Guid.NewGuid());
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        Assert.True(lease.Reserve(principal, first));
        Assert.False(lease.Claim(principal, second, "/vitreum-browser-projection/first"));
        Assert.True(lease.BindReserved(principal, first, "/vitreum-browser-projection/first"));
        Assert.False(lease.Claim(principal, second, "/vitreum-browser-projection/first"));
        Assert.True(lease.Authorize(principal, first, "/vitreum-browser-projection/first"));
    }

    [Fact]
    public void InactiveStatusClearsStaleLeaseButKeepsAnInFlightStartReservation()
    {
        var lease = new VitreumBrowserProjectionLease();
        var principal = new VitreumPrincipal(Guid.NewGuid(), Guid.NewGuid());
        var session = Guid.NewGuid();

        Assert.True(lease.Bind(principal, session, "/vitreum-browser-projection/stale"));
        lease.ClearInactive(principal);
        Assert.False(lease.Authorize(principal, session, "/vitreum-browser-projection/stale"));

        Assert.True(lease.Reserve(principal, session));
        lease.ClearInactive(principal);
        Assert.True(lease.BindReserved(principal, session, "/vitreum-browser-projection/next"));
    }
}
