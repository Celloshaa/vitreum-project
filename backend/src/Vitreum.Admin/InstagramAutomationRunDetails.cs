using Microsoft.AspNetCore.Mvc;
using Vitreum.Social;

namespace Vitreum.Admin;

public sealed record InstagramAutomationTraceStep(string Type, string? NodeId, string? SubjectId, string? Status, string? At, string? Note);
public sealed record InstagramAutomationRunDetail(string Id, string AutomationId, string Kind, string Status,
    string? SubjectId, string? SubjectName, string? SubjectHandle, string StartedAt, string? EndedAt,
    string? ExitReason, string? Error, decimal StepsDone, string? CurrentNodeId,
    IReadOnlyList<InstagramAutomationTraceStep>? Trace);
public sealed record InstagramAutomationRunEvent(string Action, string? Status, string? NodeId, string? NodeType,
    string? SourceHandle, decimal? DurationMilliseconds, string? Error, string? Platform, string? At, bool MetadataAvailable);

public sealed partial class InstagramAutomationsController
{
    [HttpGet("{automationId}/runs/{runId}")]
    public async Task<ActionResult<InstagramAutomationRunDetail>> Run(string automationId, string runId,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        if (!ValidId(automationId) || !ValidId(runId))
            return BadRequest();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, new AutomationRun(automationId, runId),
                cancellationToken: cancellationToken);
            var run = result.RequirePayload<InstagramProviderAutomationRunDetail>();
            return new InstagramAutomationRunDetail(run.Id, run.AutomationId, run.Kind.Value, run.Status.Value,
                run.Subject?.Id, run.Subject?.Name, run.Subject?.Handle, run.StartedAt, run.EndedAt,
                run.ExitReason, run.Error, run.Steps.Done, run.Steps.CurrentNodeId,
                run.Trace?.Select(step => new InstagramAutomationTraceStep(step.Type, step.NodeId, step.SubjectId,
                    step.Status, step.At, step.Note)).ToArray());
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error.Code));
        }
    }

    [HttpGet("{automationId}/runs/{runId}/events")]
    public async Task<ActionResult<IReadOnlyList<InstagramAutomationRunEvent>>> RunEvents(string automationId, string runId,
        [FromQuery] int limit = 500, CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        if (!ValidId(automationId) || !ValidId(runId) || limit is < 1 or > 2000)
            return BadRequest();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, new AutomationRunEvents(automationId, runId, limit),
                cancellationToken: cancellationToken);
            return result.RequirePayload<InstagramProviderListAutomationRunEventsResponse>().Data.Select(step =>
                new InstagramAutomationRunEvent(step.Action, step.Status, step.NodeId, step.NodeType, step.SourceHandle,
                    step.DurationMs, step.ErrorMessage, step.Platform, step.At, step.Meta is not null)).ToArray();
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error.Code));
        }
    }
}
