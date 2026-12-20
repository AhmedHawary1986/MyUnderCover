using Microsoft.Extensions.AI;
using UnderCover.Agent.Api;

namespace UnderCover.Agent.Tools;

public static class ToolInvoker
{
    // A refusal goes back to the model as text, so it can read the reason and correct itself.
    public static async ValueTask<object?> InvokeAsync(FunctionInvocationContext context, CancellationToken ct)
    {
        try
        {
            return await context.Function.InvokeAsync(context.Arguments, ct);
        }
        catch (ApiException ex)
        {
            return $"Refused: {ex.Message}";
        }
    }
}
