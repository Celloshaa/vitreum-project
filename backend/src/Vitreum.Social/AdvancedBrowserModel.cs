namespace Vitreum.Social;

public sealed record AdvancedViewerStatus(
    string State,
    bool ViewerActive,
    bool ProfileStored,
    string? ProjectionPath = null);

public sealed record AdvancedViewerInput(
    string Kind,
    string Phase,
    double? X = null,
    double? Y = null,
    double? DeltaX = null,
    double? DeltaY = null,
    string? Button = null,
    string? Key = null,
    string? Code = null,
    string? Text = null,
    int Modifiers = 0);

internal sealed record AdvancedBrowserBridgeStatus(
    string State,
    bool ViewerActive,
    bool ProfileStored,
    string? ExpectedUsername,
    string? ProjectionPath = null);

internal sealed record AdvancedBrowserBridgeStart(
    string ProfileId,
    string ExpectedUsername,
    string ExpectedPlatformUserId);

internal sealed record AdvancedBrowserBridgeDisconnect(
    string ExpectedPlatformUserId);
