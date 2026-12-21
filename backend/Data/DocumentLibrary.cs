using System.Text.RegularExpressions;

namespace UnderCover.Backend.Data;

public sealed record DocumentSection(string SectionId, string Document, string Title, string Text);

public static partial class DocumentLibrary
{
    private const string TopicSectionId = "manual-7";

    private static readonly Lazy<IReadOnlyList<DocumentSection>> Loaded = new(() =>
    [
        .. Parse("manual", "Claims manual", ReadContent("claims_manual.md")),
        .. Parse("wording", "Policy wording", ReadContent("policy_wording.md")),
    ]);

    public static IReadOnlyList<DocumentSection> Sections => Loaded.Value;

    // Section 7 of the manual is long and its topics are unrelated, so each topic can also be read on its own.
    public static List<DocumentSection> Parse(string idPrefix, string document, string markdown)
    {
        var sections = new List<DocumentSection>();
        foreach (var part in SectionStart().Split(markdown.ReplaceLineEndings("\n")).Skip(1))
        {
            var text = part.Trim();
            var title = text.Split('\n')[0]["## ".Length..];
            var sectionId = $"{idPrefix}-{title.Split('.')[0]}";
            sections.Add(new DocumentSection(sectionId, document, title, text));
            if (sectionId == TopicSectionId)
            {
                sections.AddRange(Topic().Matches(text).Select(topic => new DocumentSection(
                    $"{sectionId}-{topic.Groups["name"].Value.ToLowerInvariant().Replace(' ', '-')}",
                    document,
                    topic.Groups["name"].Value,
                    topic.Value)));
            }
        }

        return sections;
    }

    private static string ReadContent(string fileName) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Content", fileName));

    [GeneratedRegex(@"^(?=## \d+\. )", RegexOptions.Multiline)]
    private static partial Regex SectionStart();

    [GeneratedRegex(@"^\*\*(?<name>[^*]+)\.\*\* .+$", RegexOptions.Multiline)]
    private static partial Regex Topic();
}
