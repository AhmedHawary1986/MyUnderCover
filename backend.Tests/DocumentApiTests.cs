using System.Net;
using System.Net.Http.Json;
using UnderCover.Backend.Data;
using UnderCover.Backend.Models;
using Xunit;

namespace UnderCover.Backend.Tests;

public class DocumentApiTests(UnderCoverApiFactory factory) : IClassFixture<UnderCoverApiFactory>
{
    [Fact]
    public async Task ListDocumentSections_ListsEverySectionAndTheTopicsOfManualSection7()
    {
        var sections = await factory.CreateClient().GetFromJsonAsync<List<DocumentSectionDto>>("/api/documents/sections");

        var topics = sections!.Where(s => s.SectionId.StartsWith("manual-7-")).ToList();
        var whole = sections!.Except(topics).ToList();
        Assert.Equal(Enumerable.Range(1, 14).Select(n => $"manual-{n}"), whole.Where(s => s.Document == "Claims manual").Select(s => s.SectionId));
        Assert.Equal(Enumerable.Range(1, 12).Select(n => $"wording-{n}"), whole.Where(s => s.Document == "Policy wording").Select(s => s.SectionId));
        Assert.Equal(26, whole.Count);
        Assert.Contains(new DocumentSectionDto("manual-9", "Claims manual", "9. Repeat claims"), sections!);
        Assert.Equal(12, topics.Count);
        Assert.Contains(new DocumentSectionDto("manual-7-wild-animals", "Claims manual", "Wild animals"), topics);
    }

    [Fact]
    public async Task GetDocumentSection_ReturnsOneTopicOnlyAnd404ForAnUnknownId()
    {
        var client = factory.CreateClient();

        var topic = await client.GetStringAsync("/api/documents/sections/manual-7-wild-animals");
        Assert.StartsWith("**Wild animals.**", topic);
        Assert.EndsWith("from safari lodges.", topic);
        Assert.DoesNotContain("Waiting periods", topic);

        var section = await client.GetStringAsync("/api/documents/sections/wording-3");
        Assert.StartsWith("## 3. Trip Delay", section);
        Assert.DoesNotContain("## 4.", section);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/documents/sections/manual-99")).StatusCode);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void Parse_ReadsTheSameTopicsWithEitherLineEnding(string lineEnding)
    {
        var markdown = string.Join(lineEnding, "# Manual", "", "Intro.", "", "## 7. Notes", "", "**Vehicles.** Locked.", "", "**Wild animals.** Monkeys.", "", "## 8. Next", "", "Text.");

        var sections = DocumentLibrary.Parse("manual", "Claims manual", markdown);

        Assert.Equal(
            [
                new DocumentSection("manual-7", "Claims manual", "7. Notes", "## 7. Notes\n\n**Vehicles.** Locked.\n\n**Wild animals.** Monkeys."),
                new DocumentSection("manual-7-vehicles", "Claims manual", "Vehicles", "**Vehicles.** Locked."),
                new DocumentSection("manual-7-wild-animals", "Claims manual", "Wild animals", "**Wild animals.** Monkeys."),
                new DocumentSection("manual-8", "Claims manual", "8. Next", "## 8. Next\n\nText."),
            ],
            sections);
    }
}
