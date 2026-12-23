namespace Vitreum.Admin;

public static class OwnerMemoryDecisionKinds
{
    public const string Answer = "answer";
    public const string Clarify = "clarify";
    public const string Apply = "apply";
}

public static class PublicCommentDecisionKinds
{
    public const string Draft = "draft";
    public const string NoReply = "no_reply";
}

public sealed class OwnerMemoryDecision
{
    public string Kind { get; set; } = OwnerMemoryDecisionKinds.Answer;
    public string Reply { get; set; } = string.Empty;
    public List<OwnerMemoryAddition> Additions { get; set; } = [];
    public List<OwnerMemoryRevision> Revisions { get; set; } = [];
    public List<OwnerMemoryRetirement> Retirements { get; set; } = [];
}

public sealed class OwnerMemoryAddition
{
    public string Statement { get; set; } = string.Empty;
    public List<Guid> ImageMediaIds { get; set; } = [];
}

public sealed class OwnerMemoryRevision
{
    public Guid ItemId { get; set; }
    public Guid ObservedVersionId { get; set; }
    public string Statement { get; set; } = string.Empty;
    public List<Guid>? ImageMediaIds { get; set; }
}

public sealed class OwnerMemoryRetirement
{
    public Guid ItemId { get; set; }
    public Guid VersionId { get; set; }
}

public sealed class OwnerConsolidationReview
{
    public string Kind { get; set; } = OwnerMemoryDecisionKinds.Apply;
    public string Reply { get; set; } = string.Empty;
    public List<OwnerMemoryRevision> Revisions { get; set; } = [];
    public List<OwnerMemoryRetirement> Retirements { get; set; } = [];
}

public sealed class PublicCommentDecision
{
    public string Kind { get; set; } = PublicCommentDecisionKinds.NoReply;
    public string Reply { get; set; } = string.Empty;
}
