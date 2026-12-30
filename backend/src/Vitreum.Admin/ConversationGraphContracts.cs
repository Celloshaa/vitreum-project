using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vitreum.Admin;

public static class ActionNeedPendingRelations
{
    public const string None = "none";
    public const string Answer = "answer";
    public const string Unrelated = "unrelated";
    public const string AnswerAndNewRequest = "answer_and_new_request";

    public static bool IsKnown(string? value) =>
        value is None or Answer or Unrelated or AnswerAndNewRequest;
}

public static class ActionNeedTopicRelations
{
    public const string Continue = "continue";
    public const string NewTopic = "new_topic";

    public static bool IsKnown(string? value) => value is Continue or NewTopic;
}

public static class ConversationCapabilities
{
    public const string KnowledgeAnswer = "K1";
    public const string KnowledgeUpdate = "K2";
    public const string Calendar = "C";
    public const string Settings = "S";
    public const string Handoff = "H";

    public static IReadOnlyList<string> All { get; } =
        [KnowledgeAnswer, KnowledgeUpdate, Calendar, Settings, Handoff];

    public static bool IsKnown(string? value) =>
        value is KnowledgeAnswer or KnowledgeUpdate or Calendar or Settings or Handoff;
}

[JsonConverter(typeof(JsonStringEnumConverter<SelectedNodeOutcome>))]
public enum SelectedNodeOutcome
{
    [JsonStringEnumMemberName("succeeded")] Succeeded,
    [JsonStringEnumMemberName("no_op")] NoOp,
    [JsonStringEnumMemberName("awaiting_input")] AwaitingInput,
    [JsonStringEnumMemberName("awaiting_authorization")] AwaitingAuthorization,
    [JsonStringEnumMemberName("failed")] Failed,
    [JsonStringEnumMemberName("ambiguous")] Ambiguous,
    [JsonStringEnumMemberName("cancelled")] Cancelled
}

public static class SelectedNodeOutcomes
{
    public const SelectedNodeOutcome Succeeded = SelectedNodeOutcome.Succeeded;
    public const SelectedNodeOutcome NoOp = SelectedNodeOutcome.NoOp;
    public const SelectedNodeOutcome AwaitingInput = SelectedNodeOutcome.AwaitingInput;
    public const SelectedNodeOutcome AwaitingAuthorization = SelectedNodeOutcome.AwaitingAuthorization;
    public const SelectedNodeOutcome Failed = SelectedNodeOutcome.Failed;
    public const SelectedNodeOutcome Ambiguous = SelectedNodeOutcome.Ambiguous;
    public const SelectedNodeOutcome Cancelled = SelectedNodeOutcome.Cancelled;

    public static bool IsKnown(SelectedNodeOutcome? value) =>
        value is Succeeded or NoOp or AwaitingInput or AwaitingAuthorization or Failed or Ambiguous or Cancelled;
}

[JsonConverter(typeof(JsonStringEnumConverter<NodeResponseDisposition>))]
public enum NodeResponseDisposition
{
    [JsonStringEnumMemberName("answer")]
    Answer,
    [JsonStringEnumMemberName("clarify")]
    Clarify,
    [JsonStringEnumMemberName("no_reply")]
    NoReply
}

public static class NodeResponseDispositions
{
    public const NodeResponseDisposition Answer = NodeResponseDisposition.Answer;
    public const NodeResponseDisposition Clarify = NodeResponseDisposition.Clarify;
    public const NodeResponseDisposition NoReply = NodeResponseDisposition.NoReply;

    public static bool IsKnown(NodeResponseDisposition? value) => value is Answer or Clarify or NoReply;
}

public static class ConversationTextFields
{
    public const string Text = "text";
    public const string Transcript = "transcript";
}

public static class SearchRelevance
{
    public const string Relevant = "relevant";
    public const string Irrelevant = "irrelevant";
    public const string Uncertain = "uncertain";

    public static bool IsKnown(string? value) => value is Relevant or Irrelevant or Uncertain;
}

public static class MemoryChangeOperations
{
    public const string Create = "create";
    public const string Update = "update";
    public const string Remove = "remove";

    public static bool IsKnown(string? value) => value is Create or Update or Remove;
}

public static class UnresolvedNeedKinds
{
    public const string Reference = "reference";
    public const string Order = "order";
    public const string Scope = "scope";

    public static bool IsKnown(string? value) => value is Reference or Order or Scope;
}

public sealed class ActionNeedDecision
{
    [JsonPropertyName("pending_relation")]
    public string? PendingRelation { get; set; } = ActionNeedPendingRelations.None;

    [JsonPropertyName("pending_source_turn_id")]
    public string? PendingSourceTurnId { get; set; }

    [JsonPropertyName("knowledge_answer")]
    public bool KnowledgeAnswer { get; set; }

    [JsonPropertyName("knowledge_update")]
    [System.ComponentModel.Description("Owner teaching, correcting or deleting business facts. Tone, response instructions and other personalization changes belong to settings, not business facts.")]
    public bool KnowledgeUpdate { get; set; }

    [JsonPropertyName("calendar")]
    public bool Calendar { get; set; }

    [JsonPropertyName("settings")]
    [System.ComponentModel.Description("Owner changes tone, wording, response instructions or personalization, including 'from now on reply like this'. Use the Settings node/apply_settings rather than storing these preferences as business facts.")]
    public bool Settings { get; set; }

    [JsonPropertyName("handoff")]
    public bool Handoff { get; set; }

    // Kept for source compatibility with existing in-process callers; topic classification
    // is no longer requested from the model or used by conversation control.
    [JsonIgnore]
    public string? TopicRelation { get; set; }

    [JsonPropertyName("occurrences")]
    public List<ActionNeedOccurrence>? Occurrences { get; set; }

    [JsonPropertyName("unresolved")]
    public List<ActionNeedUnresolved>? Unresolved { get; set; }
}

public sealed class ActionNeedOccurrence
{
    [JsonPropertyName("capability")]
    public string? Capability { get; set; }

    [JsonPropertyName("sourceRefs")]
    public List<ConversationSourceReference>? SourceRefs { get; set; }

    [JsonPropertyName("dependsOn")]
    public List<int>? DependsOn { get; set; }
}

public sealed class ConversationSourceReference
{
    [JsonPropertyName("messageId")]
    public string? MessageId { get; set; }

    [JsonPropertyName("textField")]
    public string? TextField { get; set; }

    [JsonPropertyName("start")]
    public int? Start { get; set; }

    [JsonPropertyName("end")]
    public int? End { get; set; }

    [JsonPropertyName("mediaIds")]
    public List<string>? MediaIds { get; set; }
}

public sealed class ActionNeedUnresolved
{
    [JsonPropertyName("occurrence")]
    public int Occurrence { get; set; }

    [JsonPropertyName("sourceRefs")]
    public List<ConversationSourceReference>? SourceRefs { get; set; }

    [JsonPropertyName("kind")]
    public string? Kind { get; set; }
}

public sealed class SelectedNodeResult
{
    [JsonPropertyName("outcome")]
    public SelectedNodeOutcome? Outcome { get; set; }

    [JsonPropertyName("response")]
    [System.ComponentModel.Description("Required for succeeded and no_op results: disposition answer or clarify with nonempty text, or no_reply with null text only when silence is required.")]
    public NodeResponse? Response { get; set; }

    [JsonPropertyName("missingFields")]
    public List<string>? MissingFields { get; set; }

    [JsonPropertyName("failure")]
    public NodeFailure? Failure { get; set; }

    [JsonPropertyName("lastPageJudgments")]
    public List<SearchMemoryJudgment>? LastPageJudgments { get; set; }
}

public sealed class NodeResponse
{
    [JsonPropertyName("disposition")]
    [JsonRequired]
    public NodeResponseDisposition? Disposition { get; set; }

    [JsonPropertyName("text")]
    [JsonRequired]
    [System.ComponentModel.Description("Required and nonempty for answer/clarify; null only for no_reply.")]
    public string? Text { get; set; }

    [JsonPropertyName("evidenceIds")]
    [JsonConverter(typeof(TolerantGuidListConverter))]
    public List<Guid>? EvidenceIds { get; set; }

    [JsonPropertyName("resultReferences")]
    public List<string>? ResultReferences { get; set; }
}

public sealed class TolerantGuidListConverter : JsonConverter<List<Guid>?>
{
    public override List<Guid>? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        var ids = new List<Guid>();
        if (reader.TokenType != JsonTokenType.StartArray)
        {
            reader.Skip();
            return ids;
        }

        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            if (reader.TokenType == JsonTokenType.String && Guid.TryParse(reader.GetString(), out var id))
            {
                ids.Add(id);
            }
            else if (reader.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray)
            {
                reader.Skip();
            }
        }

        return ids;
    }

    public override void Write(Utf8JsonWriter writer, List<Guid>? value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        foreach (var id in value ?? [])
        {
            writer.WriteStringValue(id);
        }

        writer.WriteEndArray();
    }
}

public sealed class NodeFailure
{
    [JsonPropertyName("category")]
    public string? Category { get; set; }

    [JsonPropertyName("certainty")]
    public string? Certainty { get; set; }

    [JsonPropertyName("recovery")]
    public string? Recovery { get; set; }
}

public sealed class SearchMemoryJudgment
{
    [JsonPropertyName("itemId")]
    public Guid ItemId { get; set; }

    [JsonPropertyName("relevance")]
    public string? Relevance { get; set; }
}

public sealed class MemoryChangeInput
{
    [JsonPropertyName("operation")]
    public string? Operation { get; set; }

    [JsonPropertyName("itemId")]
    public Guid? ItemId { get; set; }

    [JsonPropertyName("statement")]
    public string? Statement { get; set; }

    [JsonPropertyName("mediaIds")]
    public List<Guid>? MediaIds { get; set; }
}

public sealed class SettingsChangeInput
{
    [JsonPropertyName("field")]
    [JsonRequired]
    public string? Field { get; set; }

    [JsonPropertyName("value")]
    [System.ComponentModel.Description("Scalar value for the selected field. Custom tone wording belongs in toneText; instruction changes belong in responseInstruction or an editable node field.")]
    public string? Value { get; set; }

    [JsonPropertyName("values")]
    public List<string>? Values { get; set; }
}

public sealed class SearchMemoryCandidateResult
{
    [JsonPropertyName("itemId")]
    public Guid ItemId { get; set; }

    [JsonPropertyName("statement")]
    public string Statement { get; set; } = string.Empty;

    [JsonPropertyName("updatedAt")]
    public DateTimeOffset UpdatedAt { get; set; }

    [JsonPropertyName("originOwnerId")]
    public Guid? OriginOwnerId { get; set; }

    [JsonPropertyName("originClientMessageId")]
    public Guid? OriginClientMessageId { get; set; }

    [JsonPropertyName("legacyKind")]
    public string? LegacyKind { get; set; }

    [JsonPropertyName("legacyKey")]
    public string? LegacyKey { get; set; }

    [JsonPropertyName("legacyEffectiveFrom")]
    public DateTimeOffset? LegacyEffectiveFrom { get; set; }

    [JsonPropertyName("legacyEffectiveUntil")]
    public DateTimeOffset? LegacyEffectiveUntil { get; set; }

    [JsonPropertyName("legacyStatus")]
    public string? LegacyStatus { get; set; }

    [JsonPropertyName("legacySourceName")]
    public string? LegacySourceName { get; set; }

    [JsonPropertyName("legacySourceUri")]
    public string? LegacySourceUri { get; set; }

    [JsonPropertyName("mediaIds")]
    public List<Guid> MediaIds { get; set; } = [];
}

public sealed class SearchMemoryPageResult
{
    [JsonPropertyName("page")]
    public int Page { get; set; }

    [JsonPropertyName("candidates")]
    public List<SearchMemoryCandidateResult> Candidates { get; set; } = [];

    [JsonPropertyName("hasMore")]
    public bool HasMore { get; set; }

    [JsonPropertyName("imagesAttached")]
    public List<Guid> ImagesAttached { get; set; } = [];

    [JsonPropertyName("imageOverflow")]
    public bool ImageOverflow { get; set; }

    [JsonPropertyName("error")]
    public string? Error { get; set; }
}
