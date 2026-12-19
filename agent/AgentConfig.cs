using System.ClientModel;
using Microsoft.Extensions.AI;
using OpenAI;

namespace UnderCover.Agent;

public static class AgentConfig
{
    public const string DefaultModel = "deepseek/deepseek-v4.1-flash";

    public static string GetModelName(Func<string, string?>? getEnv = null)
    {
        var lookup = getEnv ?? Environment.GetEnvironmentVariable;
        var configured = lookup("MODEL_NAME");
        return string.IsNullOrWhiteSpace(configured) ? DefaultModel : configured.Trim();
    }

    public static IChatClient CreateOpenRouterClient(string apiKey, string modelName)
    {
        var options = new OpenAIClientOptions { Endpoint = new Uri("https://openrouter.ai/api/v1") };
        var client = new OpenAIClient(new ApiKeyCredential(apiKey), options);
        return client.GetChatClient(modelName).AsIChatClient();
    }
}
