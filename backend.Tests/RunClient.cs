using System.Net;
using System.Net.Http.Json;
using UnderCover.Backend.Models;
using Xunit;

namespace UnderCover.Backend.Tests;

internal static class RunClient
{
    public static Task<int> StartRunAsync(this HttpClient client, params string[] claimIds) =>
        client.StartCappedRunAsync("test/model", null, claimIds);

    public static async Task<int> StartCappedRunAsync(this HttpClient client, string model, int? cap, params string[] claimIds)
    {
        var response = await client.PostAsJsonAsync("/api/model-runs", new StartModelRunRequest(model, cap));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var runId = (await response.Content.ReadFromJsonAsync<ModelRunDto>())!.ModelRunId;
        if (claimIds.Length > 0)
        {
            var items = claimIds.Select(id => new NewTodoItem($"Work claim {id}", id)).ToList();
            var added = await client.PostAsJsonAsync($"/api/model-runs/{runId}/todos", new AddTodoItemsRequest(items));
            Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        }

        return runId;
    }
}
