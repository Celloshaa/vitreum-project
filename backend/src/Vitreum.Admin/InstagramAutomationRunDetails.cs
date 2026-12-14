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

public sealed record InstagramAutomationJobFailure(decimal? Index, string Code, string? Message);
public sealed record InstagramAutomationRewindResult(string AutomationId, string? ActivatedAt, string? Skipped,
    string? WindowStart, decimal PostsRead, decimal ReadFailures, decimal CommentsRead, decimal AlreadyAnswered,
    decimal DmsQueued, decimal KeywordMisses, decimal OtherSkips, bool Capped, bool Complete, bool? AlreadyRewound);
public sealed record InstagramAutomationJobDetail(string Id, string Kind, string Status, decimal Done, decimal Total,
    decimal? Enrolled, IReadOnlyList<InstagramAutomationJobFailure> Failures, InstagramAutomationRewindResult? Rewind);

public sealed partial class InstagramAutomationsController
{
    [HttpGet("jobs/{jobId}")]
    public async Task<ActionResult<InstagramAutomationJobDetail>> Job(string jobId, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null) return Unauthorized();
        if (CrossSite()) return StatusCode(403);
        if (!ValidId(jobId)) return BadRequest();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, new AutomationJob(jobId), cancellationToken: cancellationToken);
            var job = result.RequirePayload<InstagramProviderJob>();
            if (job.SequenceEnrollmentJob is { } enrollment && enrollment.Id == jobId)
                return new InstagramAutomationJobDetail(enrollment.Id, enrollment.Type, enrollment.Status.Value,
                    enrollment.Progress.Done, enrollment.Progress.Total, enrollment.Result?.Enrolled,
                    enrollment.Errors.Select(error => new InstagramAutomationJobFailure(null, error.Code, error.Message))
                        .Concat(enrollment.Result?.Failed.Select(failed => new InstagramAutomationJobFailure(failed.Index, failed.Reason.Value, null)) ?? []).ToArray(), null);
            if (job.CommentAutomationRewindJob is { } rewind && rewind.Id == jobId)
                return new InstagramAutomationJobDetail(rewind.Id, rewind.Type, rewind.Status.Value,
                    rewind.Progress.Done, rewind.Progress.Total, null,
                    rewind.Errors.Select(error => new InstagramAutomationJobFailure(null, error.Code, error.Message)).ToArray(),
                    rewind.Result is { } value ? new InstagramAutomationRewindResult(value.AutomationId, value.ActivatedAt,
                        value.Skipped, value.WindowStart, value.PostsRead, value.ReadFailures, value.CommentsRead,
                        value.AlreadyAnswered, value.DmsQueued, value.KeywordMisses, value.OtherSkips, value.Capped,
                        value.Complete, value.AlreadyRewound) : null);
            return StatusCode(503);
        }
        catch (SocialProviderException error) { return StatusCode(ProviderStatus(error.Code)); }
    }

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
