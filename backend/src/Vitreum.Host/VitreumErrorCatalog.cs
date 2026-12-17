using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Volo.Abp.AspNetCore.ExceptionHandling;
using Volo.Abp.ExceptionHandling;
using Volo.Abp.ExceptionHandling.Localization;
using Volo.Abp.Http;
using Volo.Abp.Localization.ExceptionHandling;
using Vitreum.Social;

namespace Vitreum.Host;

public static class VitreumErrorCatalog
{
    private static readonly IReadOnlyDictionary<string, string> KnownMessages =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["identity.invalid_credentials"] = "The email or password you entered is incorrect.",
            ["identity.credentials_required"] = "Enter your email and password to continue.",
            ["identity.user_not_found"] = "We couldn’t find an account with those details. Please try again.",
            ["identity.username_taken"] = "That username is already in use. Please choose another.",
            ["identity.external_identity_required"] = "Continue with Google to sign in to this account.",
            ["identity.google_not_configured"] = "Google sign-in is not available right now. Please try again later.",
            ["identity.google_exchange_failed"] = "We couldn’t sign you in with Google. Please try again.",
            ["identity.google_invalid_token"] = "We couldn’t sign you in with Google. Please try again.",
            ["identity.google_invalid_nonce"] = "We couldn’t sign you in with Google. Please try again.",

            ["social.connection_account_invalid"] = "That Instagram account isn’t available for connection. Please try again from your dashboard.",
            ["social.connect_attempt_missing"] = "Your Instagram connection expired. Please start connecting again from your dashboard.",
            ["social.account_mismatch"] = "That Instagram account doesn’t match this connection. Please try again from your dashboard.",
            ["social.callback_invalid"] = "We couldn’t complete the Instagram connection. Please start again from your dashboard.",
            ["social.account_not_found"] = "We couldn’t find that Instagram account. Please try again from your dashboard.",
            ["social.account_unhealthy"] = "This Instagram account needs attention before it can be used. Please try again from your dashboard.",
            ["social.account_already_bound"] = "This Instagram account is already connected to another Vitreum account. Disconnect it there first or choose a different account.",
            ["social.recovery_invalid"] = "We couldn’t recover this Instagram connection. Please start again from your dashboard.",
            ["social.provider_billing_required"] = "You can’t connect another Instagram account right now. Your account wasn’t changed. Please try again when account capacity is available.",
            ["social.provider_rate_limited"] = "Instagram is receiving too many requests right now. Please wait a moment and try again.",
            ["social.provider_not_configured"] = "Instagram connection isn’t available right now. Please try again later.",
            ["social.instagram_connection_required"] = "Connect your Instagram account before continuing.",
            ["social.command_intent_conflict"] = "This request conflicts with an earlier action. Refresh and try again.",
            ["social.reconciliation_unproven"] = "We couldn’t confirm the earlier Instagram action. Please check the account before trying again.",
            ["social.reconciliation_unsupported"] = "This Instagram action can’t be retried automatically. Please check the account and try again.",
            ["social.instagram_post_metric_scope_mismatch"] = "Instagram needs additional permissions to load these metrics.",
            ["social.instagram_relationship_participant_unavailable"] = "This Instagram conversation participant isn’t available right now.",
            ["social.instagram_mention_sync_not_found"] = "The Instagram mentions sync wasn’t found. Please refresh and try again.",
            ["social.instagram_media_upload_not_found"] = "The Instagram media upload wasn’t found. Please start the upload again.",
            ["social.instagram_queue_job_not_found"] = "The Instagram queue job wasn’t found. Please refresh and try again.",
            ["social.authorization_url_missing"] = "Instagram authorization could not be started. Please try again.",

            ["social.vitreum_browser_official_required"] = "Connect your Instagram account and make sure it’s healthy before turning on Instagram Coaching.",
            ["social.vitreum_browser_unavailable"] = "Vitreum Browser couldn’t start right now. Please try again in a moment.",
        };

    public static IReadOnlyDictionary<string, string> Messages => KnownMessages;

    public static string MessageFor(string code)
    {
        if (KnownMessages.TryGetValue(code, out var message))
        {
            return message;
        }

        if (code.StartsWith("social.instagram_", StringComparison.Ordinal) &&
            code.EndsWith("_unconfirmed", StringComparison.Ordinal))
        {
            return "Instagram didn’t confirm this action. Please refresh and check the result before trying again.";
        }

        if (code.StartsWith("social.vitreum_browser_", StringComparison.Ordinal))
        {
            return "Vitreum Browser couldn’t complete that action. Please try again.";
        }

        if (code.StartsWith("social.", StringComparison.Ordinal))
        {
            return "We couldn’t complete that Instagram action. Please try again.";
        }

        return "We couldn’t complete your sign-in. Please try again.";
    }

    public static bool TryGetCode(Exception exception, out string code)
    {
        if (exception is IHasErrorCode { Code: { Length: > 0 } errorCode })
        {
            code = errorCode;
            return true;
        }

        if (exception is SocialProviderException providerException &&
            !string.IsNullOrWhiteSpace(providerException.Code))
        {
            code = $"social.{providerException.Code}";
            return true;
        }

        code = string.Empty;
        return false;
    }

    public static bool IsKnownNamespace(string code)
    {
        return code.StartsWith("identity.", StringComparison.Ordinal) ||
               code.StartsWith("social.", StringComparison.Ordinal);
    }
}

public sealed class VitreumExceptionToErrorInfoConverter : DefaultExceptionToErrorInfoConverter
{
    public VitreumExceptionToErrorInfoConverter(
        IOptions<AbpExceptionHandlingOptions> exceptionHandlingOptions,
        IOptions<AbpExceptionLocalizationOptions> localizationOptions,
        IStringLocalizerFactory stringLocalizerFactory,
        IStringLocalizer<AbpExceptionHandlingResource> stringLocalizer,
        IServiceProvider serviceProvider)
        : base(
            exceptionHandlingOptions,
            localizationOptions,
            stringLocalizerFactory,
            stringLocalizer,
            serviceProvider)
    {
    }

    protected override RemoteServiceErrorInfo CreateErrorInfoWithoutCode(
        Exception exception,
        AbpExceptionHandlingOptions options)
    {
        var errorInfo = base.CreateErrorInfoWithoutCode(exception, options);
        var actual = TryToGetActualException(exception);
        if (!VitreumErrorCatalog.TryGetCode(actual, out var code) ||
            !VitreumErrorCatalog.IsKnownNamespace(code))
        {
            return errorInfo;
        }

        errorInfo.Code = code;
        errorInfo.Message = VitreumErrorCatalog.MessageFor(code);
        errorInfo.Details = null;
        errorInfo.Data = null;
        errorInfo.ValidationErrors = null;
        return errorInfo;
    }
}
