using Microsoft.Extensions.AI;

namespace UnderCover.Agent.Tests;

public sealed record ModelRequest(List<ChatMessage> Messages, ChatOptions Options)
{
    public string SystemPrompt => Messages[0].Text;

    public string UserPrompt => Messages[1].Text;

    public IEnumerable<string> ToolResults =>
        Messages.SelectMany(m => m.Contents).OfType<FunctionResultContent>().Select(r => r.Result?.ToString() ?? string.Empty);

    public int Replies => Messages.Count(m => m.Role == ChatRole.Assistant);

    public string AllText => string.Join('\n', Messages.Select(m => m.Text).Concat(ToolResults));
}

// Answers each request with a function of the conversation so far, and keeps every request for the assertions.
public sealed class StubModel(Func<ModelRequest, CancellationToken, Task<ChatResponse>> reply) : IChatClient
{
    public StubModel(Func<ModelRequest, ChatResponse> reply)
        : this((request, _) => Task.FromResult(reply(request)))
    {
    }

    public List<ModelRequest> Requests { get; } = [];

    public static ChatResponse Say(string text) => new(new ChatMessage(ChatRole.Assistant, text));

    public static ChatResponse Call(params (string Name, object Arguments)[] calls) =>
        new(new ChatMessage(ChatRole.Assistant, [.. calls.Select(ToCall)]));

    public static (string Name, object Arguments) Decide(string decision, decimal payout) =>
        ("record_decision", new { decision, payout, calculation = "Sum.", reason = "Reason.", policySection = "Section 3" });

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var request = new ModelRequest(messages.ToList(), options!);
        Requests.Add(request);
        return reply(request, cancellationToken);
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }

    private static AIContent ToCall((string Name, object Arguments) call) =>
        new FunctionCallContent(
            Guid.NewGuid().ToString("N"),
            call.Name,
            call.Arguments.GetType().GetProperties().ToDictionary(p => p.Name, p => p.GetValue(call.Arguments)));
}
