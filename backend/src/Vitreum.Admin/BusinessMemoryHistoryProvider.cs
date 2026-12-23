using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Vitreum.AI;
using Vitreum.Knowledge;

namespace Vitreum.Admin;

internal sealed record BusinessMemoryHistoryScope(
    Guid TenantId,
    Guid OwnerId,
    long Head,
    long TokenBudget)
{
    internal const string StateKey = "vitreum.business-memory.history-scope";
}

public sealed class BusinessMemoryHistoryProvider(
    BusinessMemoryStore store,
    VstV1Meter meter) : ChatHistoryProvider
{
    protected override async ValueTask<IEnumerable<ChatMessage>> ProvideChatHistoryAsync(
        InvokingContext context,
        CancellationToken cancellationToken = default)
    {
        var scope = context.Session?.StateBag.GetValue<BusinessMemoryHistoryScope>(
            BusinessMemoryHistoryScope.StateKey)
            ?? throw new InvalidOperationException("Business Memory history scope is required.");

        var turns = await store.ReadConversationAsync(
            scope.TenantId,
            scope.OwnerId,
            cancellationToken);
        return SelectHistory(turns, scope.Head, scope.TokenBudget, meter).Messages;
    }

    internal static (IReadOnlyList<ChatMessage> Messages, long Tokens) SelectHistory(
        IReadOnlyList<BusinessMemoryTurnRecord> turns,
        long head,
        long tokenBudget,
        VstV1Meter meter)
    {
        var selected = new List<ChatMessage>();
        long used = 0;

        for (var index = turns.Count - 1; index >= 0; index--)
        {
            var turn = turns[index];
            if (turn.Sequence > head || string.IsNullOrWhiteSpace(turn.Text))
            {
                continue;
            }

            var group = new List<ChatMessage>
            {
                new(ChatRole.User, FormatUserHistoryText(turn))
            };
            if (string.IsNullOrWhiteSpace(turn.ErrorCode) && !string.IsNullOrWhiteSpace(turn.Reply))
            {
                group.Add(new ChatMessage(ChatRole.Assistant, turn.Reply));
            }

            var tokens = group.Sum(message => meter.CountText(message.Text));
            if (used + tokens > tokenBudget)
            {
                break;
            }

            selected.InsertRange(0, group);
            used += tokens;
        }

        return (selected, used);
    }

    private static string FormatUserHistoryText(BusinessMemoryTurnRecord turn)
    {
        if (turn.Images.Count == 0)
        {
            return turn.Text!;
        }

        var media = string.Join(", ", turn.Images.Select(image => image.MediaId.ToString("N")));
        return $"{turn.Text}\n[attached image mediaIds: {media}]";
    }

    protected override ValueTask StoreChatHistoryAsync(
        InvokedContext context,
        CancellationToken cancellationToken = default) =>
        ValueTask.CompletedTask;
}
