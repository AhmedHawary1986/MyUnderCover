namespace UnderCover.Evals;

public sealed record EvalCommand(bool Tiny, int Times)
{
    public const string Usage = "Usage: dotnet run --project evals [-- [--tiny] [--times NUMBER]]";

    public static EvalCommand? Parse(string[] args) => args switch
    {
        [] => new EvalCommand(false, 1),
        ["--tiny", .. var rest] => Parse(rest) is { } command ? command with { Tiny = true } : null,
        ["--times", var value, .. var rest] when int.TryParse(value, out var times) && times > 0 =>
            Parse(rest) is { } command ? command with { Times = times } : null,
        _ => null,
    };
}
