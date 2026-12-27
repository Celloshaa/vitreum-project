using Volo.Abp.Domain.Entities;

namespace Vitreum.Social;

public static class AdvancedCheckStates
{
    public const string Valid = "valid";
    public const string LoggedOut = "logged_out";
    public const string Expired = "expired";
    public const string Challenge = "challenge";
    public const string WrongAccount = "wrong_account";
    public const string TemporaryUnknown = "temporary_unknown";
    public const string Unchecked = "unchecked";
}

public static class AdvancedStatusMessages
{
    public const string AccountNeedsReconnect =
        "اتصال حساب اینستاگرام نیاز به تمدید دارد؛ لطفاً دوباره وصل کنید.";
    public const string AccountInactive =
        "حساب متصل اینستاگرام غیرفعال شده است. برای مدیریت دایرکت و پیام‌ها دوباره وصل کنید.";
    public const string Mismatch =
        "حساب Advanced با حساب متصل به Vitreum یکسان نیست. برای فعال شدن Advanced با همان حساب متصل وارد شوید، یا در بخش اتصال حساب، حساب فعلی را غیرفعال و همین حساب را وصل کنید.";
    public const string LoginRequired =
        "نشست Advanced تمام شده است؛ لطفاً دوباره وارد شوید.";
    public const string WrongAccountConnected =
        "در مرورگر Advanced حساب دیگری وارد شده است. برای ادامه با حساب متصل وارد شوید، یا حساب متصل را عوض کنید.";
    public const string WrongAccountSelected =
        "در مرورگر Advanced حساب دیگری وارد شده است. برای ادامه با حساب انتخاب‌شدهٔ Advanced وارد شوید، یا حساب انتخاب‌شده را عوض کنید.";
    public const string Challenge =
        "حساب Advanced به تأیید هویت نیاز دارد؛ لطفاً در مرورگر Advanced مرحله تأیید را کامل کنید.";
    public const string TemporaryUnknown =
        "وضعیت حساب Advanced هنوز مشخص نشده است؛ لطفاً دوباره بررسی کنید یا وارد شوید.";
    public const string Unchecked =
        "وضعیت حساب Advanced هنوز بررسی نشده است؛ لطفاً بررسی کنید یا وارد شوید.";
    public const string Inactive =
        "Advanced غیرفعال است؛ برای استفاده دوباره آن را فعال کنید.";
    public const string ReauthRequired =
        "نشست Advanced به ورود دوباره نیاز دارد؛ لطفاً دوباره وارد شوید.";
}

public sealed class AdvancedSettings
{
    private AdvancedSettings()
    {
    }

    internal AdvancedSettings(Guid tenantId, Guid userId)
    {
        TenantId = tenantId;
        UserId = userId;
    }

    public Guid TenantId { get; private set; }

    public Guid UserId { get; private set; }

    public bool Active { get; private set; }

    public Guid? SelectedProfileId { get; private set; }

    internal void Select(Guid? profileId)
    {
        SelectedProfileId = profileId;
    }

    internal void SetActive(bool active)
    {
        Active = active;
    }
}

public sealed class AdvancedProfile : Entity<Guid>
{
    private AdvancedProfile()
    {
    }

    internal AdvancedProfile(
        Guid id,
        Guid tenantId,
        Guid userId,
        string verifiedInstagramUserId,
        string? username,
        string profileReference)
        : base(id)
    {
        TenantId = tenantId;
        UserId = userId;
        VerifiedInstagramUserId = verifiedInstagramUserId;
        Username = username;
        ProfileReference = profileReference;
        CheckState = AdvancedCheckStates.Unchecked;
    }

    public Guid TenantId { get; private set; }

    public Guid UserId { get; private set; }

    public string VerifiedInstagramUserId { get; private set; } = string.Empty;

    public string? Username { get; private set; }

    public string ProfileReference { get; private set; } = string.Empty;

    public string CheckState { get; private set; } = AdvancedCheckStates.Unchecked;

    public string? CheckReason { get; private set; }

    public DateTimeOffset? CheckedAt { get; private set; }

    public DateTimeOffset? CheckOccurredAt { get; private set; }

    public string? CheckSourceId { get; private set; }

    internal void UpdateIdentity(string? username, string profileReference)
    {
        if (!string.IsNullOrWhiteSpace(username))
        {
            Username = username.Trim();
        }

        ProfileReference = profileReference;
    }

    internal void RecordCheck(
        string state,
        string? reason,
        DateTimeOffset checkedAt,
        DateTimeOffset? occurredAt,
        string sourceId)
    {
        CheckState = state;
        CheckReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        CheckedAt = checkedAt;
        CheckOccurredAt = occurredAt;
        CheckSourceId = sourceId;
    }
}

internal sealed record AdvancedConnectedAccountEvidence(
    Guid BindingId,
    bool Connected,
    bool ProvedConnected,
    string? Username,
    string NativeIdentityNamespace,
    string? VerifiedNativeAccountId,
    long AuthorizationGeneration);

internal sealed record AdvancedBrowserContext(
    AdvancedSettings? PersistedSettings,
    AdvancedSettings Settings,
    AdvancedProfile? SelectedProfile,
    IReadOnlyList<AdvancedProfile> Profiles,
    AdvancedConnectedAccountEvidence? Connection,
    AdvancedStatusSnapshot Status);

internal sealed record AdvancedNativeCheck(
    string SourceId,
    string NativeState,
    string? Reason,
    DateTimeOffset? OccurredAt,
    string? ProfileReference,
    string? VerifiedInstagramUserId,
    string? Username,
    Guid? ExpectedSelectedProfileId,
    bool AllowSelectionChange);

public sealed record AdvancedStatusSnapshot(
    string State,
    string? Message,
    bool Active,
    bool HasProfile,
    string? DisplayName,
    string? VerifiedInstagramUserId,
    string? ProfileReference,
    string? CheckReason,
    DateTimeOffset? CheckedAt,
    DateTimeOffset? CheckOccurredAt,
    string? CheckSourceId);
