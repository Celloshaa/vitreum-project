using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.Uow;

namespace Vitreum.AI;

internal sealed class PersonalizationState
{
    public required List<InstructionDefault> Instructions { get; init; }
    public required List<ToneDefault> Tones { get; init; }
    public required List<UserToneInstruction> ToneOverrides { get; init; }
    public required List<UserNodeInstruction> NodeOverrides { get; init; }
    public required List<OperatorSetting> Settings { get; init; }
    public Personalization? Current { get; set; }
}

public sealed class PersonalizationStore(
    IDbContextProvider<VitreumAiDbContext> contexts,
    IUnitOfWorkManager units)
{
    public async Task<PersonalizationView> ReadAsync(
        Guid tenantId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var state = await ReadStateAsync(tenantId, userId, cancellationToken);
        return BuildView(state);
    }

    public async Task<PersonalizationSnapshot> ReadPolicyAsync(
        Guid tenantId,
        Guid userId,
        string channelKey,
        CancellationToken cancellationToken = default)
    {
        var state = await ReadStateAsync(tenantId, userId, cancellationToken);
        return BuildPolicy(state, channelKey);
    }

    public async Task<PersonalizationUpdate> PatchAsync(
        Guid tenantId,
        Guid userId,
        PersonalizationPatch patch,
        string? channelKey = null,
        CancellationToken cancellationToken = default)
    {
        if (channelKey is not null && PersonalizationChannelRegistry.Find(channelKey) is null)
        {
            throw new PersonalizationConfigurationException(
                $"Unregistered personalization channel '{channelKey}'.");
        }

        PersonalizationUpdate result;
        using (var uow = units.Begin(
                   new AbpUnitOfWorkOptions
                   {
                       IsTransactional = true,
                       IsolationLevel = IsolationLevel.ReadCommitted
                   },
                   requiresNew: true))
        {
            var db = await contexts.GetDbContextAsync();
            result = await ApplyCoreAsync(db, tenantId, userId, patch, channelKey, cancellationToken);
            await uow.CompleteAsync(cancellationToken);
        }

        return result;
    }

    public async Task<PersonalizationUpdate> ApplyInUnitAsync(
        Guid tenantId,
        Guid userId,
        PersonalizationPatch patch,
        string? channelKey = null,
        CancellationToken cancellationToken = default)
    {
        if (units.Current?.Options.IsTransactional != true)
        {
            throw new InvalidOperationException(
                "Personalization changes inside a shared transaction require a transactional unit of work.");
        }

        if (channelKey is not null && PersonalizationChannelRegistry.Find(channelKey) is null)
        {
            throw new PersonalizationConfigurationException(
                $"Unregistered personalization channel '{channelKey}'.");
        }

        var db = await contexts.GetDbContextAsync();
        return await ApplyCoreAsync(db, tenantId, userId, patch, channelKey, cancellationToken);
    }

    private static async Task<PersonalizationUpdate> ApplyCoreAsync(
        VitreumAiDbContext db,
        Guid tenantId,
        Guid userId,
        PersonalizationPatch patch,
        string? channelKey,
        CancellationToken cancellationToken)
    {
        var scopeKey = $"personalization:{tenantId:D}:{userId:D}";
        await db.Database.ExecuteSqlInterpolatedAsync($"""
                SELECT pg_advisory_xact_lock(hashtextextended({scopeKey}, 0))
                """, cancellationToken);
        var state = await LoadAsync(db, tenantId, userId, tracking: true, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var current = state.Current;
        if (current is null)
        {
            current = new Personalization(tenantId, userId, now);
            db.Personalizations.Add(current);
            state.Current = current;
        }

        var defaultToneKey = ResolveSetting(state.Settings, OperatorSettingKeys.DefaultToneKey);
        EnsureToneExists(state, defaultToneKey);

        if (patch.ToneKeySpecified && patch.ToneKey is not null)
        {
            EnsureToneExistsForPatch(state, patch.ToneKey.Trim());
        }

        if (patch.ResponseInstructionSpecified)
        {
            current.SetResponseInstruction(NormalizeInstructionText(patch.ResponseInstruction));
        }

        if (patch.ToneKeySpecified)
        {
            current.SetToneKey(patch.ToneKey?.Trim());
        }

        if (patch.WarmthSpecified)
        {
            current.SetWarmth(NormalizeInstructionText(patch.Warmth));
        }

        if (patch.EnthusiasmSpecified)
        {
            current.SetEnthusiasm(NormalizeInstructionText(patch.Enthusiasm));
        }

        if (patch.HeadersAndListsSpecified)
        {
            current.SetHeadersAndLists(NormalizeInstructionText(patch.HeadersAndLists));
        }

        if (patch.EmojiSpecified)
        {
            current.SetEmoji(NormalizeInstructionText(patch.Emoji));
        }

        if (patch.ToneTextSpecified)
        {
            var targetToneKey = patch.ToneKeySpecified
                ? patch.ToneKey?.Trim() ?? defaultToneKey
                : NormalizeToneKey(current.ToneKey) ?? defaultToneKey;
            EnsureToneExists(state, targetToneKey);
            var text = NormalizeInstructionText(patch.ToneText);
            var existing = state.ToneOverrides.FirstOrDefault(
                item => string.Equals(item.ToneKey, targetToneKey, StringComparison.Ordinal));
            if (text is null)
            {
                if (existing is not null)
                {
                    db.UserToneInstructions.Remove(existing);
                    state.ToneOverrides.Remove(existing);
                }
            }
            else if (existing is null)
            {
                var added = new UserToneInstruction(tenantId, userId, targetToneKey, text);
                db.UserToneInstructions.Add(added);
                state.ToneOverrides.Add(added);
            }
            else
            {
                existing.SetText(text);
            }
        }

        if (patch.Channels.Count > 0)
        {
            var channels = current.Channels.Select(CloneChannel).ToList();
            foreach (var channelPatch in patch.Channels)
            {
                var registration = PersonalizationChannelRegistry.Find(channelPatch.ChannelKey)
                    ?? throw new PersonalizationValidationException(
                        "personalization.invalid_channel",
                        $"Unknown channel '{channelPatch.ChannelKey}'.");
                var entry = channels.FirstOrDefault(item =>
                    string.Equals(item.ChannelKey, registration.ChannelKey, StringComparison.Ordinal));
                if (entry is null)
                {
                    entry = new PersonalizationChannel
                    {
                        ChannelKey = registration.ChannelKey,
                        HistoryScope = registration.HistoryScope
                    };
                    channels.Add(entry);
                }

                entry.HistoryScope = registration.HistoryScope;
                if (channelPatch.ResponsePolicySpecified)
                {
                    entry.ResponsePolicy = NormalizeInstructionText(channelPatch.ResponsePolicy);
                }

                if (channelPatch.ToneKeySpecified)
                {
                    var toneKey = channelPatch.ToneKey?.Trim();
                    if (toneKey is not null)
                    {
                        EnsureToneExistsForPatch(state, toneKey);
                    }

                    entry.ToneKey = toneKey;
                }

                if (channelPatch.AllowedCapabilitiesSpecified)
                {
                    entry.AllowedCapabilities = channelPatch.AllowedCapabilities is null
                        ? null
                        : NormalizeCapabilities(registration, channelPatch.AllowedCapabilities);
                }

                if (entry.AllowedCapabilities is null &&
                    entry.ResponsePolicy is null &&
                    entry.ToneKey is null)
                {
                    channels.Remove(entry);
                }
            }

            current.SetChannels(channels);
        }

        if (patch.NodeInstructions is not null)
        {
            foreach (var pair in patch.NodeInstructions)
            {
                if (!PersonalizationNodeRegistry.IsUserEditable(pair.Key))
                {
                    throw new PersonalizationValidationException(
                        "personalization.node_not_editable",
                        $"Instruction '{pair.Key}' is not user-editable.");
                }

                if (!state.Instructions.Any(item =>
                        string.Equals(item.NodeKey, pair.Key, StringComparison.Ordinal)))
                {
                    throw new PersonalizationConfigurationException(
                        $"Missing instruction seed '{pair.Key}'.");
                }

                var text = NormalizeInstructionText(pair.Value);
                var existing = state.NodeOverrides.FirstOrDefault(item =>
                    string.Equals(item.NodeKey, pair.Key, StringComparison.Ordinal));
                if (text is null)
                {
                    if (existing is not null)
                    {
                        db.UserNodeInstructions.Remove(existing);
                        state.NodeOverrides.Remove(existing);
                    }
                }
                else if (existing is null)
                {
                    var added = new UserNodeInstruction(tenantId, userId, pair.Key, text);
                    db.UserNodeInstructions.Add(added);
                    state.NodeOverrides.Add(added);
                }
                else
                {
                    existing.SetText(text);
                }
            }
        }

        current.Touch(now);
        await db.SaveChangesAsync(cancellationToken);
        return new PersonalizationUpdate(
            BuildView(state),
            channelKey is null ? null : BuildPolicy(state, channelKey));
    }

    public async Task<int> ResolveChatHistoryTokenLimitAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        await ReadAsync(async (db, ct) =>
        {
            var settings = await db.OperatorSettings.AsNoTracking()
                .Where(item => item.Key == OperatorSettingKeys.KbChatHistoryTokenLimit &&
                               (item.UserId == null || item.UserId == userId))
                .ToListAsync(ct);
            var value = ResolveSetting(settings, OperatorSettingKeys.KbChatHistoryTokenLimit);
            return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var limit) && limit > 0
                ? limit
                : throw new PersonalizationConfigurationException(
                    $"Operator setting '{OperatorSettingKeys.KbChatHistoryTokenLimit}' must be a positive integer.");
        }, cancellationToken);

    private async Task<T> ReadAsync<T>(
        Func<VitreumAiDbContext, CancellationToken, Task<T>> read,
        CancellationToken cancellationToken)
    {
        var ownsUnit = units.Current is null;
        using var uow = ownsUnit ? units.Begin(isTransactional: false) : null;
        var db = await contexts.GetDbContextAsync();
        var result = await read(db, cancellationToken);
        if (uow is not null)
        {
            await uow.CompleteAsync(cancellationToken);
        }

        return result;
    }

    private async Task<PersonalizationState> ReadStateAsync(
        Guid tenantId,
        Guid userId,
        CancellationToken cancellationToken) =>
        await ReadAsync(
            (db, ct) => LoadAsync(db, tenantId, userId, tracking: false, ct),
            cancellationToken);

    private static async Task<PersonalizationState> LoadAsync(
        VitreumAiDbContext db,
        Guid tenantId,
        Guid userId,
        bool tracking,
        CancellationToken cancellationToken)
    {
        var instructions = tracking
            ? await db.InstructionDefaults.ToListAsync(cancellationToken)
            : await db.InstructionDefaults.AsNoTracking().ToListAsync(cancellationToken);
        var tones = tracking
            ? await db.ToneDefaults.ToListAsync(cancellationToken)
            : await db.ToneDefaults.AsNoTracking().ToListAsync(cancellationToken);
        var toneOverrides = tracking
            ? await db.UserToneInstructions
                .Where(item => item.TenantId == tenantId && item.UserId == userId)
                .ToListAsync(cancellationToken)
            : await db.UserToneInstructions.AsNoTracking()
                .Where(item => item.TenantId == tenantId && item.UserId == userId)
                .ToListAsync(cancellationToken);
        var nodeOverrides = tracking
            ? await db.UserNodeInstructions
                .Where(item => item.TenantId == tenantId && item.UserId == userId)
                .ToListAsync(cancellationToken)
            : await db.UserNodeInstructions.AsNoTracking()
                .Where(item => item.TenantId == tenantId && item.UserId == userId)
                .ToListAsync(cancellationToken);
        var current = tracking
            ? await db.Personalizations.SingleOrDefaultAsync(
                item => item.TenantId == tenantId && item.UserId == userId,
                cancellationToken)
            : await db.Personalizations.AsNoTracking().SingleOrDefaultAsync(
                item => item.TenantId == tenantId && item.UserId == userId,
                cancellationToken);
        var settings = await db.OperatorSettings.AsNoTracking()
            .Where(item => item.UserId == null || item.UserId == userId)
            .ToListAsync(cancellationToken);
        return new PersonalizationState
        {
            Instructions = instructions,
            Tones = tones,
            ToneOverrides = toneOverrides,
            NodeOverrides = nodeOverrides,
            Settings = settings,
            Current = current
        };
    }

    private static PersonalizationView BuildView(PersonalizationState state)
    {
        var defaultToneKey = ResolveSetting(state.Settings, OperatorSettingKeys.DefaultToneKey);
        EnsureToneExists(state, defaultToneKey);
        var current = state.Current;
        var toneKey = NormalizeToneKey(current?.ToneKey) ?? defaultToneKey;
        EnsureToneExists(state, toneKey);
        var tones = state.Tones
            .OrderBy(item => string.Equals(item.ToneKey, defaultToneKey, StringComparison.Ordinal) ? 0 : 1)
            .ThenBy(item => item.ToneKey, StringComparer.Ordinal)
            .Select(item => new PersonalizationToneView(
                item.ToneKey,
                item.DisplayNameFa,
                state.ToneOverrides.FirstOrDefault(value =>
                    string.Equals(value.ToneKey, item.ToneKey, StringComparison.Ordinal))?.Text ?? item.Text,
                state.ToneOverrides.Any(value =>
                    string.Equals(value.ToneKey, item.ToneKey, StringComparison.Ordinal))))
            .ToArray();
        var channels = PersonalizationChannelRegistry.All
            .Select(registration => BuildChannelView(state, registration, current, toneKey))
            .ToArray();
        var nodes = PersonalizationNodeRegistry.UserEditableKeys
            .Select(nodeKey =>
            {
                var row = state.Instructions.FirstOrDefault(item =>
                    string.Equals(item.NodeKey, nodeKey, StringComparison.Ordinal))
                    ?? throw new PersonalizationConfigurationException(
                        $"Missing instruction seed '{nodeKey}'.");
                var overrideText = state.NodeOverrides.FirstOrDefault(item =>
                    string.Equals(item.NodeKey, nodeKey, StringComparison.Ordinal))?.Text;
                return new PersonalizationNodeView(
                    row.NodeKey,
                    row.DisplayNameFa,
                    row.Text,
                    overrideText);
            })
            .ToArray();
        return new PersonalizationView(
            NormalizeInstructionText(current?.ResponseInstruction),
            toneKey,
            ResolveToneText(state, toneKey),
            NormalizeInstructionText(current?.Warmth),
            NormalizeInstructionText(current?.Enthusiasm),
            NormalizeInstructionText(current?.HeadersAndLists),
            NormalizeInstructionText(current?.Emoji),
            tones,
            channels,
            nodes);
    }

    private static PersonalizationChannelView BuildChannelView(
        PersonalizationState state,
        PersonalizationChannelRegistration registration,
        Personalization? current,
        string userToneKey)
    {
        var entry = current?.Channels.FirstOrDefault(item =>
            string.Equals(item.ChannelKey, registration.ChannelKey, StringComparison.Ordinal));
        var allowed = entry?.AllowedCapabilities is null
            ? registration.ServerCapabilities
            : IntersectCapabilities(registration, entry.AllowedCapabilities);
        var storedPolicy = NormalizeInstructionText(entry?.ResponsePolicy);
        var defaultPolicy = state.Instructions.FirstOrDefault(item =>
            string.Equals(
                item.NodeKey,
                $"{PersonalizationInstructionKeys.ChannelPrefix}{registration.ChannelKey}{PersonalizationInstructionKeys.ResponsePolicySuffix}",
                StringComparison.Ordinal))?.Text;
        var channelToneKey = NormalizeToneKey(entry?.ToneKey);
        var effectiveToneKey = channelToneKey ?? userToneKey;
        EnsureToneExists(state, effectiveToneKey);
        return new PersonalizationChannelView(
            registration.ChannelKey,
            registration.HistoryScope,
            allowed,
            registration.ServerCapabilities,
            storedPolicy ?? defaultPolicy,
            storedPolicy is not null,
            channelToneKey,
            effectiveToneKey,
            ResolveToneText(state, effectiveToneKey));
    }

    private static PersonalizationSnapshot BuildPolicy(PersonalizationState state, string channelKey)
    {
        var registration = PersonalizationChannelRegistry.Find(channelKey)
            ?? throw new PersonalizationConfigurationException(
                $"Unregistered personalization channel '{channelKey}'.");
        var defaultToneKey = ResolveSetting(state.Settings, OperatorSettingKeys.DefaultToneKey);
        EnsureToneExists(state, defaultToneKey);
        var current = state.Current;
        var toneKey = NormalizeToneKey(current?.ToneKey) ?? defaultToneKey;
        EnsureToneExists(state, toneKey);
        var entry = current?.Channels.FirstOrDefault(item =>
            string.Equals(item.ChannelKey, registration.ChannelKey, StringComparison.Ordinal));
        var allowed = entry?.AllowedCapabilities is null
            ? registration.ServerCapabilities
            : IntersectCapabilities(registration, entry.AllowedCapabilities);
        var storedPolicy = NormalizeInstructionText(entry?.ResponsePolicy);
        var channelPolicy = storedPolicy ?? state.Instructions.FirstOrDefault(item =>
            string.Equals(
                item.NodeKey,
                $"{PersonalizationInstructionKeys.ChannelPrefix}{registration.ChannelKey}{PersonalizationInstructionKeys.ResponsePolicySuffix}",
                StringComparison.Ordinal))?.Text;
        var channelToneKey = NormalizeToneKey(entry?.ToneKey);
        if (channelToneKey is not null)
        {
            EnsureToneExists(state, channelToneKey);
        }

        var operatorInstructions = state.Instructions.ToDictionary(
            item => item.NodeKey,
            item => item.Text,
            StringComparer.Ordinal);
        var toneDefaults = state.Tones.ToDictionary(
            item => item.ToneKey,
            item => item.Text,
            StringComparer.Ordinal);
        var toneOverrides = state.ToneOverrides.ToDictionary(
            item => item.ToneKey,
            item => item.Text,
            StringComparer.Ordinal);
        var userNodeInstructions = state.NodeOverrides
            .Where(item => PersonalizationNodeRegistry.IsUserEditable(item.NodeKey))
            .ToDictionary(item => item.NodeKey, item => item.Text, StringComparer.Ordinal);
        return new PersonalizationSnapshot(
            registration.ChannelKey,
            registration.HistoryScope,
            allowed,
            defaultToneKey,
            NormalizeInstructionText(current?.ResponseInstruction),
            toneKey,
            ResolveToneText(state, toneKey),
            channelToneKey,
            channelToneKey is null ? null : ResolveToneText(state, channelToneKey),
            channelPolicy,
            NormalizeInstructionText(current?.Warmth),
            NormalizeInstructionText(current?.Enthusiasm),
            NormalizeInstructionText(current?.HeadersAndLists),
            NormalizeInstructionText(current?.Emoji),
            toneDefaults,
            toneOverrides,
            operatorInstructions,
            userNodeInstructions);
    }

    private static string ResolveSetting(
        IReadOnlyList<OperatorSetting> settings,
        string key)
    {
        var userValue = settings.FirstOrDefault(item =>
            string.Equals(item.Key, key, StringComparison.Ordinal) && item.UserId is not null);
        var globalValue = settings.FirstOrDefault(item =>
            string.Equals(item.Key, key, StringComparison.Ordinal) && item.UserId is null);
        var value = userValue?.Value ?? globalValue?.Value;
        return string.IsNullOrWhiteSpace(value)
            ? throw new PersonalizationConfigurationException(
                $"Missing operator setting '{key}'.")
            : value.Trim();
    }

    private static void EnsureToneExists(PersonalizationState state, string toneKey)
    {
        if (!state.Tones.Any(item => string.Equals(item.ToneKey, toneKey, StringComparison.Ordinal)))
        {
            throw new PersonalizationConfigurationException(
                $"Missing tone seed '{toneKey}'.");
        }
    }

    private static void EnsureToneExistsForPatch(PersonalizationState state, string toneKey)
    {
        if (!state.Tones.Any(item => string.Equals(item.ToneKey, toneKey, StringComparison.Ordinal)))
        {
            throw new PersonalizationValidationException(
                "personalization.invalid_tone",
                $"Unknown tone '{toneKey}'.");
        }
    }

    private static string ResolveToneText(PersonalizationState state, string toneKey)
    {
        var tone = state.Tones.FirstOrDefault(item =>
            string.Equals(item.ToneKey, toneKey, StringComparison.Ordinal))
            ?? throw new PersonalizationConfigurationException(
                $"Missing tone seed '{toneKey}'.");
        return state.ToneOverrides.FirstOrDefault(item =>
            string.Equals(item.ToneKey, toneKey, StringComparison.Ordinal))?.Text ?? tone.Text;
    }

    private static string[] IntersectCapabilities(
        PersonalizationChannelRegistration registration,
        IReadOnlyList<string> requested) =>
        registration.ServerCapabilities
            .Where(capability => requested.Contains(capability, StringComparer.Ordinal))
            .ToArray();

    private static List<string> NormalizeCapabilities(
        PersonalizationChannelRegistration registration,
        IReadOnlyList<string> requested)
    {
        var result = new List<string>();
        foreach (var capability in requested)
        {
            if (!PersonalizationCapabilities.IsKnown(capability))
            {
                throw new PersonalizationValidationException(
                    "personalization.invalid_capability",
                    $"Unknown capability '{capability}'.");
            }

            if (!registration.ServerCapabilities.Contains(capability, StringComparer.Ordinal))
            {
                throw new PersonalizationValidationException(
                    "personalization.capability_not_allowed",
                    $"Capability '{capability}' is not available for channel '{registration.ChannelKey}'.");
            }

            if (!result.Contains(capability, StringComparer.Ordinal))
            {
                result.Add(capability);
            }
        }

        return result;
    }

    private static PersonalizationChannel CloneChannel(PersonalizationChannel source) => new()
    {
        ChannelKey = source.ChannelKey,
        HistoryScope = source.HistoryScope,
        AllowedCapabilities = source.AllowedCapabilities is null ? null : [.. source.AllowedCapabilities],
        ResponsePolicy = source.ResponsePolicy,
        ToneKey = source.ToneKey
    };

    private static string? NormalizeInstructionText(string? value) => value?.Trim();

    private static string? NormalizeToneKey(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
