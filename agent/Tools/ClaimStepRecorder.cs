using Microsoft.Extensions.AI;
using UnderCover.Agent.Api;

namespace UnderCover.Agent.Tools;

// Records every tool call on the claim, so the handlers can follow the work.
public sealed class ClaimStepRecorder(ClaimContext claim)
{
    public async ValueTask<object?> InvokeAsync(FunctionInvocationContext context, CancellationToken ct)
    {
        var name = context.Function.Name;
        await RecordAsync(StepKind.ToolCall, $"{name}({string.Join(", ", context.Arguments.Values)})", ct);
        try
        {
            var result = await ToolInvoker.InvokeAsync(context, ct);
            await (FindSectionRead(context) is { } section
                ? RecordAsync(StepKind.SectionRead, $"{section.Document}: {section.Title}", ct)
                : RecordAsync(StepKind.ToolResult, $"{name}: {result}", ct));
            return result;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await RecordAsync(StepKind.ToolResult, $"{name} failed: {ex.Message}", ct);
            throw;
        }
    }

    public Task RecordAsync(StepKind kind, string text, CancellationToken ct) =>
        claim.Api.RecordStepAsync(claim.ClaimId, new(claim.ThreadId, kind, StepText.Shorten(text)), ct);

    private DocumentSection? FindSectionRead(FunctionInvocationContext context) =>
        context.Function.Name == ClaimTools.ReadSection
            ? claim.Sections.FirstOrDefault(s => s.SectionId == context.Arguments["sectionId"]?.ToString())
            : null;
}
