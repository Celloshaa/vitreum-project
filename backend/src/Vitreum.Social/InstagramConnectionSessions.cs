namespace Vitreum.Social;

public sealed record InstagramConnectionTheme(
    string? Heading = null,
    string? TrustLine = null,
    string? ConsentLine = null,
    string? StatusLine = null,
    string? ButtonLabel = null,
    string? PrimaryColor = null,
    string? AccentColor = null,
    string? PageColor = null,
    string? CardColor = null,
    string? TextColor = null,
    int? CornerRadius = null,
    string? Font = null,
    string? BannerStyle = null,
    string? TrustLineIcon = null,
    string? ConsentLineIcon = null,
    IReadOnlyList<string>? Hide = null,
    string? TermsUrl = null,
    string? PrivacyUrl = null);
public sealed record InstagramConnectionOptions(
    InstagramConnectionLogin? Login = null, bool? HostedSelection = null, bool? ForceReauth = null,
    string? ExpectedUsername = null,
    IReadOnlyList<string>? Scopes = null, bool? Welcome = null,
    string? BrandName = null,
    string? PrimaryColor = null,
    string? LogoUrl = null,
    InstagramConnectionTheme? WelcomeTheme = null);
public sealed record InstagramConnectionChoice(string Id, string Name, string Kind, string? Detail, string? PictureUrl,
    string? Username, string? InstagramAccountId, string? AccountId, decimal? Followers, string? Category, IReadOnlyList<string>? Tasks);
public sealed record InstagramConnectionSession(string Id, string ProfileId, string Status, string? AuthUrl,
    IReadOnlyList<string> AccountIds, IReadOnlyList<InstagramConnectionChoice>? Options, string? ErrorCode, string? ErrorMessage,
    string CreatedAt, string ExpiresAt);
public sealed record InstagramConnectionSelection(IReadOnlyList<string> OptionIds);
public sealed record InstagramConnectionCode(string Code, string State);
public sealed record InstagramConnectionBindingSelection(string AccountId);
