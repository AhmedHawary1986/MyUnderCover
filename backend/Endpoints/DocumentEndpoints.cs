using UnderCover.Backend.Data;
using UnderCover.Backend.Models;

namespace UnderCover.Backend.Endpoints;

public static class DocumentEndpoints
{
    private const string Markdown = "text/markdown";

    public static void MapDocumentEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/documents/sections", ListSections)
            .WithName("ListDocumentSections")
            .WithSummary("Lists the sections and topics of the claims manual and the policy wording.");

        app.MapGet("/api/documents/sections/{sectionId}", GetSection)
            .WithName("GetDocumentSection")
            .WithSummary("Returns one section or topic of the claims manual or the policy wording as Markdown.");

        app.MapGet("/api/agent/instructions/claim", () => ReadInstructionsAsync("claim_instructions.md"))
            .WithName("GetClaimInstructions")
            .WithSummary("Returns the agent's instructions for working a claim as Markdown.");

        app.MapGet("/api/agent/instructions/queue", () => ReadInstructionsAsync("queue_instructions.md"))
            .WithName("GetQueueInstructions")
            .WithSummary("Returns the agent's instructions for running the queue as Markdown.");
    }

    private static IResult ListSections() =>
        Results.Ok(DocumentLibrary.Sections.Select(s => new DocumentSectionDto(s.SectionId, s.Document, s.Title)));

    private static IResult GetSection(string sectionId)
    {
        var section = DocumentLibrary.Sections.FirstOrDefault(s => s.SectionId == sectionId);
        return section is null
            ? Refusals.NotFound($"There is no section {sectionId}.")
            : Results.Text(section.Text, Markdown);
    }

    private static async Task<IResult> ReadInstructionsAsync(string fileName) =>
        Results.Text(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Content", fileName)), Markdown);
}
