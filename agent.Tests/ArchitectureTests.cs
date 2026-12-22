using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

namespace UnderCover.Agent.Tests;

// The structure in docs/CODE_STANDARDS.md, checked on every commit.
public class ArchitectureTests
{
    private const int MaxFileLines = 300;

    private static readonly string Root = FindRoot();

    [Fact]
    public void OnlyTheApiClientCallsTheBackend()
    {
        string[] allowed = ["agent/Api/UnderCoverApiClient.cs", "agent/Program.cs"];
        var offenders = SourceFiles("agent")
            .Where(f => !allowed.Contains(f.Path) && (f.Text.Contains("\"/api/") || f.Text.Contains("HttpClient")));

        Assert.Empty(offenders.Select(f => f.Path));
    }

    [Fact]
    public void OnlyTheLangfuseClientCallsLangfuse()
    {
        var offenders = SourceFiles("evals")
            .Where(f => f.Path != "evals/Langfuse/LangfuseApiClient.cs" && Regex.IsMatch(f.Text, @"""/?api/|\bHttpClient\b"));

        Assert.Empty(offenders.Select(f => f.Path));
    }

    [Fact]
    public void TheAgentKnowsNothingAboutTheEvaluation()
    {
        var project = File.ReadAllText(Path.Combine(Root, "agent", "UnderCover.Agent.csproj"));

        Assert.DoesNotContain("evals", project, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(SourceFiles("agent").Where(f => f.Text.Contains("evals", StringComparison.OrdinalIgnoreCase)).Select(f => f.Path));
    }

    [Fact]
    public void TheHarnessKnowsNothingAboutClaims()
    {
        var domain = new Regex(@"UnderCover\.Agent\.(Api|Tools)|\b(ClaimId|CLM-|Payout|Polic(y|ies))\b");

        Assert.Empty(SourceFiles("agent/Harness").Where(f => domain.IsMatch(f.Text)).Select(f => f.Path));
    }

    [Fact]
    public void ToolsLiveInTheToolsFolder()
    {
        var offenders = new[] { "agent", "evals" }
            .SelectMany(SourceFiles)
            .Where(f => !f.Path.Contains("/Tools/") && f.Text.Contains("StrictTool.Create(", StringComparison.Ordinal));

        Assert.Empty(offenders.Select(f => f.Path));
    }

    [Fact]
    public void BackendEndpointsLiveInTheEndpointsFolder()
    {
        var offenders = SourceFiles("backend")
            .Where(f => !f.Path.StartsWith("backend/Endpoints/") && f.Path != "backend/Program.cs")
            .Where(f => Regex.IsMatch(f.Text, @"\.Map(Get|Post|Put|Delete)\("));

        Assert.Empty(offenders.Select(f => f.Path));
    }

    [Fact]
    public void FilesStayShortEnoughToReview()
    {
        var offenders = new[] { "agent", "backend", "evals", "shared" }
            .SelectMany(SourceFiles)
            .Where(f => !f.Path.Contains("/Migrations/") && f.Text.Count(c => c == '\n') > MaxFileLines);

        Assert.Empty(offenders.Select(f => f.Path));
    }

    [Theory]
    [InlineData("claim_instructions.md")]
    [InlineData("queue_instructions.md")]
    public void InstructionsGiveAGoalAndNotAScript(string fileName)
    {
        var instructions = File.ReadAllText(Path.Combine(Root, "backend", "Content", fileName));

        Assert.Contains("Your goal is", instructions);
        Assert.DoesNotMatch(new Regex(@"^\s*\d+\. ", RegexOptions.Multiline), instructions);
        Assert.InRange(instructions.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length, 1, 450);
    }

    private static IEnumerable<(string Path, string Text)> SourceFiles(string folder) =>
        Directory.EnumerateFiles(Path.Combine(Root, folder), "*.cs", SearchOption.AllDirectories)
            .Select(path => (Path: Path.GetRelativePath(Root, path).Replace('\\', '/'), Text: File.ReadAllText(path)))
            .Where(f => !f.Path.Contains("/obj/") && !f.Path.Contains("/bin/"));

    private static string FindRoot([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, ".."));
}
