namespace UnderCover.Agent;

public static class StepText
{
    private const int MaxLength = 300;

    public static string Shorten(string text)
    {
        var line = text.ReplaceLineEndings(" ");
        return line.Length > MaxLength ? line[..MaxLength] + "..." : line;
    }
}
