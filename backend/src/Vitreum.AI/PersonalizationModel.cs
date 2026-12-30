using System.Globalization;
using System.Text.Json;

namespace Vitreum.AI;

public static class PersonalizationInstructionKeys
{
    public const string ActionNeed = "conversation.action_need";
    public const string KnowledgeRead = "knowledge.read";
    public const string KnowledgeUpdate = "knowledge.update";
    public const string Calendar = "calendar";
    public const string Settings = "settings";
    public const string Handoff = "handoff";
    public const string Response = "conversation.response";
    public const string CandidateMedia = "knowledge.candidate_media";
    public const string Evidence = "conversation.evidence";
    public const string MediaUnavailable = "conversation.media_unavailable";
    public const string MediaOverflow = "conversation.media_overflow";
    public const string ToolPrefix = "tool.";
    public const string ChannelPrefix = "channel.";
    public const string ResponsePolicySuffix = ".response_policy";
}

public static class PersonalizationCapabilities
{
    public const string KnowledgeRead = "knowledge.read";
    public const string KnowledgeUpdate = "knowledge.update";
    public const string Calendar = "calendar";
    public const string Settings = "settings";
    public const string Handoff = "handoff";

    public static IReadOnlyList<string> All { get; } =
        [KnowledgeRead, KnowledgeUpdate, Calendar, Settings];

    public static bool IsKnown(string value) =>
        string.Equals(value, Handoff, StringComparison.Ordinal) ||
        All.Contains(value, StringComparer.Ordinal);
}

public static class PersonalizationHistoryScopes
{
    public const string KbChat = "kb_chat";
    public const string DmPrivateWithPublic = "dm_private_with_public";
    public const string CommentPublic = "comment_public";
}

public static class OperatorSettingKeys
{
    public const string KbChatHistoryTokenLimit = "kb_chat_history_token_limit";
    public const string DefaultToneKey = "personalization.default_tone_key";
}

public sealed record PersonalizationChannelRegistration(
    string ChannelKey,
    string HistoryScope,
    IReadOnlyList<string> ServerCapabilities);

public static class PersonalizationChannelRegistry
{
    public const string KbChatKey = "internal.kb_chat";
    public const string InstagramDmKey = "instagram.dm";
    public const string InstagramCommentKey = "instagram.comment";

    private static readonly PersonalizationChannelRegistration KbChat = new(
        KbChatKey,
        PersonalizationHistoryScopes.KbChat,
        PersonalizationCapabilities.All);

    private static readonly PersonalizationChannelRegistration InstagramDm = new(
        InstagramDmKey,
        PersonalizationHistoryScopes.DmPrivateWithPublic,
        [PersonalizationCapabilities.KnowledgeRead, PersonalizationCapabilities.Calendar, PersonalizationCapabilities.Handoff]);

    private static readonly PersonalizationChannelRegistration InstagramComment = new(
        InstagramCommentKey,
        PersonalizationHistoryScopes.CommentPublic,
        [PersonalizationCapabilities.KnowledgeRead, PersonalizationCapabilities.Calendar, PersonalizationCapabilities.Handoff]);

    public static IReadOnlyList<PersonalizationChannelRegistration> All { get; } =
        [KbChat, InstagramDm, InstagramComment];

    public static string KeyFor(string platform, string interactionType) =>
        $"{platform}.{interactionType}";

    public static PersonalizationChannelRegistration? Find(string channelKey) =>
        All.FirstOrDefault(item => string.Equals(item.ChannelKey, channelKey, StringComparison.Ordinal));
}

public static class PersonalizationNodeRegistry
{
    public static IReadOnlyList<string> UserEditableKeys { get; } =
    [
        PersonalizationInstructionKeys.KnowledgeRead,
        PersonalizationInstructionKeys.KnowledgeUpdate,
        PersonalizationInstructionKeys.Calendar,
        PersonalizationInstructionKeys.Settings,
        PersonalizationInstructionKeys.Handoff,
        PersonalizationInstructionKeys.Response
    ];

    public static bool IsUserEditable(string nodeKey) =>
        UserEditableKeys.Contains(nodeKey, StringComparer.Ordinal);
}

public sealed class PersonalizationChannel
{
    public string ChannelKey { get; set; } = string.Empty;
    public string HistoryScope { get; set; } = string.Empty;
    public List<string>? AllowedCapabilities { get; set; }
    public string? ResponsePolicy { get; set; }
    public string? ToneKey { get; set; }
}

public sealed class PersonalizationChannelPatch
{
    public string ChannelKey { get; init; } = string.Empty;
    public bool ResponsePolicySpecified { get; init; }
    public string? ResponsePolicy { get; init; }
    public bool ToneKeySpecified { get; init; }
    public string? ToneKey { get; init; }
    public bool AllowedCapabilitiesSpecified { get; init; }
    public IReadOnlyList<string>? AllowedCapabilities { get; init; }
}

public sealed class PersonalizationPatch
{
    public bool ResponseInstructionSpecified { get; init; }
    public string? ResponseInstruction { get; init; }
    public bool ToneKeySpecified { get; init; }
    public string? ToneKey { get; init; }
    public bool ToneTextSpecified { get; init; }
    public string? ToneText { get; init; }
    public bool WarmthSpecified { get; init; }
    public string? Warmth { get; init; }
    public bool EnthusiasmSpecified { get; init; }
    public string? Enthusiasm { get; init; }
    public bool HeadersAndListsSpecified { get; init; }
    public string? HeadersAndLists { get; init; }
    public bool EmojiSpecified { get; init; }
    public string? Emoji { get; init; }
    public IReadOnlyList<PersonalizationChannelPatch> Channels { get; init; } = [];
    public IReadOnlyDictionary<string, string?>? NodeInstructions { get; init; }
}

public sealed record PersonalizationToneView(
    string Key,
    string DisplayNameFa,
    string Text,
    bool Overridden);

public sealed record PersonalizationChannelView(
    string ChannelKey,
    string HistoryScope,
    IReadOnlyList<string> AllowedCapabilities,
    IReadOnlyList<string> ServerCapabilities,
    string? ResponsePolicy,
    bool ResponsePolicyOverridden,
    string? ToneKey,
    string EffectiveToneKey,
    string EffectiveToneText);

public sealed record PersonalizationNodeView(
    string NodeKey,
    string DisplayNameFa,
    string DefaultText,
    string? OverrideText);

public sealed record PersonalizationView(
    string? ResponseInstruction,
    string ToneKey,
    string ToneText,
    string? Warmth,
    string? Enthusiasm,
    string? HeadersAndLists,
    string? Emoji,
    IReadOnlyList<PersonalizationToneView> Tones,
    IReadOnlyList<PersonalizationChannelView> Channels,
    IReadOnlyList<PersonalizationNodeView> NodeInstructions);

public sealed record PersonalizationUpdate(
    PersonalizationView View,
    PersonalizationSnapshot? Policy);

public sealed class PersonalizationSnapshot
{
    private readonly IReadOnlyDictionary<string, string> _operatorInstructions;
    private readonly IReadOnlyDictionary<string, string> _userNodeInstructions;
    private readonly IReadOnlyDictionary<string, string> _toneDefaults;
    private readonly IReadOnlyDictionary<string, string> _toneOverrides;
    private readonly string _defaultToneKey;

    internal PersonalizationSnapshot(
        string channelKey,
        string historyScope,
        IReadOnlyList<string> allowedCapabilities,
        string defaultToneKey,
        string? responseInstruction,
        string toneKey,
        string toneText,
        string? channelToneKey,
        string? channelToneText,
        string? channelResponsePolicy,
        string? warmth,
        string? enthusiasm,
        string? headersAndLists,
        string? emoji,
        IReadOnlyDictionary<string, string> toneDefaults,
        IReadOnlyDictionary<string, string> toneOverrides,
        IReadOnlyDictionary<string, string> operatorInstructions,
        IReadOnlyDictionary<string, string> userNodeInstructions)
    {
        ChannelKey = channelKey;
        HistoryScope = historyScope;
        AllowedCapabilities = allowedCapabilities;
        _defaultToneKey = defaultToneKey;
        ResponseInstruction = responseInstruction;
        ToneKey = toneKey;
        ToneText = toneText;
        ChannelToneKey = channelToneKey;
        ChannelToneText = channelToneText;
        ChannelResponsePolicy = channelResponsePolicy;
        Warmth = warmth;
        Enthusiasm = enthusiasm;
        HeadersAndLists = headersAndLists;
        Emoji = emoji;
        _toneDefaults = toneDefaults;
        _toneOverrides = toneOverrides;
        _operatorInstructions = operatorInstructions;
        _userNodeInstructions = userNodeInstructions;
    }

    public string ChannelKey { get; }
    public string HistoryScope { get; }
    public IReadOnlyList<string> AllowedCapabilities { get; }
    public string? ResponseInstruction { get; }
    public string ToneKey { get; }
    public string ToneText { get; }
    public string? ChannelToneKey { get; }
    public string? ChannelToneText { get; }
    public string? ChannelResponsePolicy { get; }
    public string? Warmth { get; }
    public string? Enthusiasm { get; }
    public string? HeadersAndLists { get; }
    public string? Emoji { get; }

    public PersonalizationSnapshot ApplyPatch(PersonalizationPatch patch)
    {
        var toneOverrides = new Dictionary<string, string>(_toneOverrides, StringComparer.Ordinal);
        var toneKey = ToneKey;
        if (patch.ToneKeySpecified)
        {
            var requestedToneKey = patch.ToneKey?.Trim();
            if (requestedToneKey is { Length: 0 })
            {
                throw new PersonalizationValidationException(
                    "personalization.invalid_tone",
                    "Tone key cannot be empty.");
            }

            toneKey = requestedToneKey ?? _defaultToneKey;
        }

        if (patch.ToneTextSpecified)
        {
            var targetToneKey = patch.ToneKeySpecified
                ? patch.ToneKey?.Trim() ?? _defaultToneKey
                : ToneKey;
            if (patch.ToneText is null)
            {
                toneOverrides.Remove(targetToneKey);
            }
            else
            {
                toneOverrides[targetToneKey] = patch.ToneText.Trim();
            }
        }

        var channelToneKey = ChannelToneKey;
        var channelToneText = ChannelToneText;
        var channelResponsePolicy = ChannelResponsePolicy;
        var allowedCapabilities = AllowedCapabilities.ToArray();
        foreach (var channel in patch.Channels.Where(item =>
                     string.Equals(item.ChannelKey, ChannelKey, StringComparison.Ordinal)))
        {
            if (channel.ResponsePolicySpecified)
            {
                channelResponsePolicy = NormalizeInstructionText(channel.ResponsePolicy);
            }

            if (channel.ToneKeySpecified)
            {
                var requestedToneKey = channel.ToneKey?.Trim();
                if (requestedToneKey is { Length: 0 })
                {
                    throw new PersonalizationValidationException(
                        "personalization.invalid_tone",
                        "Tone key cannot be empty.");
                }

                channelToneKey = requestedToneKey;
            }

            if (channel.AllowedCapabilitiesSpecified)
            {
                var server = PersonalizationChannelRegistry.Find(ChannelKey)?.ServerCapabilities ?? AllowedCapabilities;
                allowedCapabilities = channel.AllowedCapabilities is null
                    ? server.ToArray()
                    : server
                        .Where(capability => channel.AllowedCapabilities.Contains(capability, StringComparer.Ordinal))
                        .ToArray();
            }
        }

        if (channelToneKey is not null)
        {
            channelToneText = ResolveToneText(channelToneKey, toneOverrides);
        }
        else
        {
            channelToneText = null;
        }

        var nodeInstructions = new Dictionary<string, string>(_userNodeInstructions, StringComparer.Ordinal);
        if (patch.NodeInstructions is not null)
        {
            foreach (var pair in patch.NodeInstructions)
            {
                if (!PersonalizationNodeRegistry.IsUserEditable(pair.Key))
                {
                    continue;
                }

                if (pair.Value is null)
                {
                    nodeInstructions.Remove(pair.Key);
                }
                else
                {
                    nodeInstructions[pair.Key] = pair.Value.Trim();
                }
            }
        }

        return new PersonalizationSnapshot(
            ChannelKey,
            HistoryScope,
            allowedCapabilities,
            _defaultToneKey,
            patch.ResponseInstructionSpecified
                ? NormalizeInstructionText(patch.ResponseInstruction)
                : ResponseInstruction,
            toneKey,
            ResolveToneText(toneKey, toneOverrides),
            channelToneKey,
            channelToneText,
            channelResponsePolicy,
            patch.WarmthSpecified ? NormalizeInstructionText(patch.Warmth) : Warmth,
            patch.EnthusiasmSpecified ? NormalizeInstructionText(patch.Enthusiasm) : Enthusiasm,
            patch.HeadersAndListsSpecified
                ? NormalizeInstructionText(patch.HeadersAndLists)
                : HeadersAndLists,
            patch.EmojiSpecified ? NormalizeInstructionText(patch.Emoji) : Emoji,
            _toneDefaults,
            toneOverrides,
            _operatorInstructions,
            nodeInstructions);
    }

    private string ResolveToneText(
        string toneKey,
        Dictionary<string, string> toneOverrides)
    {
        if (toneOverrides.TryGetValue(toneKey, out var overrideText))
        {
            return overrideText;
        }

        return _toneDefaults.TryGetValue(toneKey, out var defaultText)
            ? defaultText
            : throw new PersonalizationConfigurationException($"Missing tone seed '{toneKey}'.");
    }

    private static string? NormalizeInstructionText(string? value) => value?.Trim();

    public string OperatorInstruction(string nodeKey) =>
        _operatorInstructions.TryGetValue(nodeKey, out var text)
            ? text
            : throw new PersonalizationConfigurationException(
                $"Missing instruction seed '{nodeKey}'.");

    public string EffectiveInstruction(string nodeKey)
    {
        var instruction = OperatorInstruction(nodeKey);
        if (PersonalizationNodeRegistry.IsUserEditable(nodeKey) &&
            _userNodeInstructions.TryGetValue(nodeKey, out var userInstruction) &&
            userInstruction.Length > 0)
        {
            return $"{instruction}\n{userInstruction}";
        }

        return instruction;
    }

    public string ComposeReplyInstructions(string nodeKey)
    {
        var builder = new System.Text.StringBuilder();
        AppendLine(builder, OperatorInstruction(PersonalizationInstructionKeys.Evidence));
        builder.AppendLine(EffectiveInstruction(nodeKey));
        var isKbChat = string.Equals(ChannelKey, PersonalizationChannelRegistry.KbChatKey, StringComparison.Ordinal);
        if (!isKbChat) AppendLine(builder, ChannelResponsePolicy);
        AppendLine(builder, ChannelToneText ?? ToneText);
        if (!isKbChat) AppendLine(builder, ResponseInstruction);
        AppendPreference(builder, "Warmth", Warmth);
        AppendPreference(builder, "Enthusiasm", Enthusiasm);
        AppendPreference(builder, "Headers and lists", HeadersAndLists);
        AppendPreference(builder, "Emoji", Emoji);
        return builder.ToString().TrimEnd();
    }

    private static void AppendLine(System.Text.StringBuilder builder, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            builder.AppendLine(value);
        }
    }

    private static void AppendPreference(System.Text.StringBuilder builder, string label, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            builder.AppendLine(CultureInfo.InvariantCulture, $"{label}: {value}");
        }
    }
}

public sealed class PersonalizationValidationException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

public sealed class PersonalizationConfigurationException(string message) : Exception(message);

internal sealed class InstructionDefault
{
    private InstructionDefault()
    {
    }

    internal InstructionDefault(string nodeKey, string displayNameFa, string text)
    {
        NodeKey = nodeKey;
        DisplayNameFa = displayNameFa;
        Text = text;
    }

    public string NodeKey { get; private set; } = string.Empty;
    public string DisplayNameFa { get; private set; } = string.Empty;
    public string Text { get; private set; } = string.Empty;
}

internal sealed class ToneDefault
{
    private ToneDefault()
    {
    }

    internal ToneDefault(string toneKey, string displayNameFa, string text)
    {
        ToneKey = toneKey;
        DisplayNameFa = displayNameFa;
        Text = text;
    }

    public string ToneKey { get; private set; } = string.Empty;
    public string DisplayNameFa { get; private set; } = string.Empty;
    public string Text { get; private set; } = string.Empty;
}

internal sealed class UserToneInstruction
{
    private UserToneInstruction()
    {
    }

    internal UserToneInstruction(Guid tenantId, Guid userId, string toneKey, string text)
    {
        TenantId = tenantId;
        UserId = userId;
        ToneKey = toneKey;
        Text = text;
    }

    public Guid TenantId { get; private set; }
    public Guid UserId { get; private set; }
    public string ToneKey { get; private set; } = string.Empty;
    public string Text { get; private set; } = string.Empty;

    internal void SetText(string text) => Text = text;
}

internal sealed class Personalization
{
    private Personalization()
    {
    }

    internal Personalization(Guid tenantId, Guid userId, DateTimeOffset updatedAt)
    {
        TenantId = tenantId;
        UserId = userId;
        Channels = [];
        UpdatedAt = updatedAt;
    }

    public Guid TenantId { get; private set; }
    public Guid UserId { get; private set; }
    public string? ResponseInstruction { get; private set; }
    public string? ToneKey { get; private set; }
    public string? Warmth { get; private set; }
    public string? Enthusiasm { get; private set; }
    public string? HeadersAndLists { get; private set; }
    public string? Emoji { get; private set; }
    public List<PersonalizationChannel> Channels { get; private set; } = [];
    public DateTimeOffset UpdatedAt { get; private set; }

    internal void SetResponseInstruction(string? value) => ResponseInstruction = value;
    internal void SetToneKey(string? value) => ToneKey = value;
    internal void SetWarmth(string? value) => Warmth = value;
    internal void SetEnthusiasm(string? value) => Enthusiasm = value;
    internal void SetHeadersAndLists(string? value) => HeadersAndLists = value;
    internal void SetEmoji(string? value) => Emoji = value;
    internal void SetChannels(List<PersonalizationChannel> value) => Channels = value;
    internal void Touch(DateTimeOffset at) => UpdatedAt = at;
}

internal sealed class UserNodeInstruction
{
    private UserNodeInstruction()
    {
    }

    internal UserNodeInstruction(Guid tenantId, Guid userId, string nodeKey, string text)
    {
        TenantId = tenantId;
        UserId = userId;
        NodeKey = nodeKey;
        Text = text;
    }

    public Guid TenantId { get; private set; }
    public Guid UserId { get; private set; }
    public string NodeKey { get; private set; } = string.Empty;
    public string Text { get; private set; } = string.Empty;

    internal void SetText(string text) => Text = text;
}

internal sealed class OperatorSetting
{
    private OperatorSetting()
    {
    }

    internal OperatorSetting(Guid id, string key, Guid? userId, string value)
    {
        Id = id;
        Key = key;
        UserId = userId;
        Value = value;
    }

    public Guid Id { get; private set; }
    public string Key { get; private set; } = string.Empty;
    public Guid? UserId { get; private set; }
    public string Value { get; private set; } = string.Empty;
}

internal static class PersonalizationJson
{
    internal static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
}
