using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.Uow;
namespace Vitreum.Social;
internal sealed class SocialCommandExecutor(IDbContextProvider<VitreumSocialDbContext> contexts, IUnitOfWorkManager units)
{
    internal static string Fingerprint(string accountId, InstagramCommand command) => Convert.ToHexStringLower(SHA256.HashData(
        Encoding.UTF8.GetBytes(accountId + ":" + command.GetType().Name + ":" + JsonSerializer.Serialize(command, command.GetType()))));
    internal async Task<InstagramWriteResult> ExecuteAsync(Guid tenant, string identity, string accountId, InstagramCommand command,
        Func<string, InstagramWriteResult> action, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(identity) || identity.Length > 256) throw new ArgumentException("Bounded command identity required.");
        var fingerprint = Fingerprint(accountId, command);
        var key = SocialOutboundCommand.Key(tenant, identity);
        using (var uow = units.Begin(requiresNew: true, isTransactional: true))
        {
            var db = await contexts.GetDbContextAsync(); var now = DateTimeOffset.UtcNow; var id = Guid.NewGuid(); var operation = command.GetType().Name;
            var inserted = await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "VitreumSocialOutboundCommands" ("Id","TenantId","CommandIdentity","Operation","ProviderAccountId","IdempotencyKey","State","Attempts","CreatedAt","UpdatedAt","Fingerprint")
                VALUES ({id},{tenant},{identity},{operation},{accountId},{key},'pending',1,{now},{now},{fingerprint})
                ON CONFLICT ("TenantId","CommandIdentity") DO NOTHING
                """, ct);
            if (inserted == 0)
            {
                var prior = await db.OutboundCommands.AsNoTracking().SingleAsync(x => x.TenantId == tenant && x.CommandIdentity == identity, ct);
                if (prior.Fingerprint != fingerprint) throw new SocialProviderException("command_intent_conflict");
                await uow.CompleteAsync(ct); return prior.ResultJson is null ? new(prior.ResourceId, prior.State) : JsonSerializer.Deserialize<InstagramWriteResult>(prior.ResultJson)!;
            }
            await uow.CompleteAsync(ct);
        }
        InstagramWriteResult result;
        try { result = action(key); }
        catch (SocialProviderException e)
        {
            // Only local refusals are known to precede execution. Provider 429/5xx/network remain ambiguous.
            var state = e.Code == "provider_not_configured" || e.Details?.RefusedBeforeExecution == true ? "failed" : "ambiguous";
            await StoreAsync(tenant, identity, new(null, state), e.Details?.RequestId, CancellationToken.None);
            throw;
        }
        catch (Exception)
        {
            await StoreAsync(tenant, identity, new(null, "ambiguous"), null, CancellationToken.None); throw;
        }
        await StoreAsync(tenant, identity, result, result.RequestId, ct); return result;
    }
    internal async Task<InstagramWriteResult> ResolveAsync(Guid tenant, string identity, string resourceId, Func<InstagramProviderResult> read, CancellationToken ct)
    {
        // Resolution never sends a write; insufficient read evidence leaves the reservation untouched.
        var evidence = read();
        using var uow = units.Begin(requiresNew: true, isTransactional: true);
        var db = await contexts.GetDbContextAsync();
        var command = await db.OutboundCommands.SingleAsync(x => x.TenantId == tenant && x.CommandIdentity == identity, ct);
        if (evidence.Id != resourceId || evidence.CorrelationId != command.IdempotencyKey) throw new SocialProviderException("reconciliation_unproven");
        if (command.Operation != nameof(CreatePost)) throw new SocialProviderException("reconciliation_unsupported");
        if (command.State is "pending" or "ambiguous") { command.State = "reconciled"; command.ResourceId = resourceId; command.UpdatedAt = DateTimeOffset.UtcNow; }
        var resolved = new InstagramWriteResult(command.ResourceId, command.State);
        command.ResultJson = JsonSerializer.Serialize(resolved);
        await db.SaveChangesAsync(ct); await uow.CompleteAsync(ct); return resolved;
    }
    private async Task StoreAsync(Guid tenant, string identity, InstagramWriteResult result, string? requestId, CancellationToken ct)
    {
        using var uow = units.Begin(requiresNew: true, isTransactional: true);
        var db = await contexts.GetDbContextAsync();
        await db.OutboundCommands.Where(x => x.TenantId == tenant && x.CommandIdentity == identity).ExecuteUpdateAsync(s => s
            .SetProperty(x => x.State, result.State).SetProperty(x => x.ResourceId, result.ResourceId)
            .SetProperty(x => x.ResultJson, JsonSerializer.Serialize(result, (JsonSerializerOptions?)null)).SetProperty(x => x.ProviderRequestId, requestId).SetProperty(x => x.UpdatedAt, DateTimeOffset.UtcNow), ct);
        await uow.CompleteAsync(ct);
    }
}
