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

public static class SelectedNodeOutcomes
{
    public const string Succeeded = "succeeded";
    public const string NoOp = "no_op";
    public const string AwaitingInput = "awaiting_input";
    public const string AwaitingAuthorization = "awaiting_authorization";
    public const string Failed = "failed";
    public const string Ambiguous = "ambiguous";
    public const string Cancelled = "cancelled";

    public static bool IsKnown(string? value) =>
        value is Succeeded or NoOp or AwaitingInput or AwaitingAuthorization or Failed or Ambiguous or Cancelled;
}

public static class NodeResponseDispositions
{
    public const string Answer = "answer";
    public const string Clarify = "clarify";
    public const string NoReply = "no_reply";

    public static bool IsKnown(string? value) => value is Answer or Clarify or NoReply;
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
    public bool KnowledgeUpdate { get; set; }

    [JsonPropertyName("calendar")]
    public bool Calendar { get; set; }

    [JsonPropertyName("settings")]
    public bool Settings { get; set; }

    [JsonPropertyName("handoff")]
    public bool Handoff { get; set; }

    [JsonPropertyName("topic_relation")]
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
    public string? Outcome { get; set; }

    [JsonPropertyName("response")]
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
    public string? Disposition { get; set; }

    [JsonPropertyName("text")]
    public string? Text { get; set; }

    [JsonPropertyName("evidenceIds")]
    public List<Guid>? EvidenceIds { get; set; }

    [JsonPropertyName("resultReferences")]
    public List<string>? ResultReferences { get; set; }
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
    public string? Field { get; set; }

    [JsonPropertyName("value")]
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

public sealed class CompactionResult
{
    [JsonPropertyName("summary")]
    public string? Summary { get; set; }
}
