namespace UnderCover.Agent;

public static class AgentConfig
{
    public const string DefaultModel = "deepseek/deepseek-v4.1-flash";

    public static string GetModelName(Func<string, string?> getEnv)
    {
        var configured = getEnv("MODEL_NAME");
        return string.IsNullOrWhiteSpace(configured) ? DefaultModel : configured.Trim();
    }
}
