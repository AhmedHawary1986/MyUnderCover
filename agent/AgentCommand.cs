namespace UnderCover.Agent;

public sealed record AgentCommand(string? ClaimId, int? Cap)
{
    public const string Usage = "Usage: dotnet run --project agent [-- CLAIM_ID | -- --cap NUMBER]";

    public static AgentCommand? Parse(string[] args) => args switch
    {
        [] => new AgentCommand(null, null),
        ["--cap", var value] when int.TryParse(value, out var cap) && cap > 0 => new AgentCommand(null, cap),
        [var claimId] when !claimId.StartsWith('-') => new AgentCommand(claimId, null),
        _ => null,
    };
}
