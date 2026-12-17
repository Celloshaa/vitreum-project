namespace Vitreum.Social;

public sealed record VitreumBrowserStartRequest(int Width, int Height);

public sealed record VitreumBrowserVisibilityRequest(string Visibility);

public sealed record VitreumBrowserStatus(
    string State,
    bool ViewerActive,
    bool ProfileStored,
    string? ProjectionPath = null);

internal sealed record VitreumBrowserBridgeStatus(
    string State,
    bool ViewerActive,
    bool ProfileStored,
    string? ExpectedUsername,
    string? ProjectionPath = null);

internal sealed record VitreumBrowserBridgeStart(
    string ProfileId,
    string ExpectedUsername,
    string ExpectedPlatformUserId,
    int Width,
    int Height);

internal sealed record VitreumBrowserBridgeDisconnect(
    string ExpectedPlatformUserId);

internal sealed record VitreumBrowserBridgeVisibility(
    string ExpectedPlatformUserId,
    string Visibility);
