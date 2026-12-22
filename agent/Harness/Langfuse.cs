using System.Text;
using OpenTelemetry;
using OpenTelemetry.Exporter;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace UnderCover.Agent.Harness;

// Credentials are the public and secret keys, encoded for basic authentication.
public sealed record LangfuseSettings(Uri BaseUrl, string Credentials)
{
    public Uri TracesEndpoint => new(BaseUrl, "api/public/otel/v1/traces");

    public string AuthorizationHeader => $"Authorization=Basic {Credentials}";
}

// Sends the harness's traces to Langfuse over OpenTelemetry when LANGFUSE_ENABLED is true.
public static class Langfuse
{
    public static LangfuseSettings? ReadSettings(Func<string, string?> getEnv)
    {
        if (!string.Equals(getEnv("LANGFUSE_ENABLED")?.Trim(), "true", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var baseUrl = Required(getEnv, "LANGFUSE_BASE_URL").TrimEnd('/');
        var credentials = $"{Required(getEnv, "LANGFUSE_PUBLIC_KEY")}:{Required(getEnv, "LANGFUSE_SECRET_KEY")}";
        return new LangfuseSettings(
            new Uri($"{baseUrl}/"),
            Convert.ToBase64String(Encoding.UTF8.GetBytes(credentials)));
    }

    // Returns null when Langfuse is off. Disposing the provider sends the traces still waiting.
    public static TracerProvider? StartTracing(Func<string, string?> getEnv) =>
        ReadSettings(getEnv) is { } settings
            ? Sdk.CreateTracerProviderBuilder()
                .ConfigureResource(r => r.AddService("undercover-agent"))
                .AddSource(AgentHarness.TelemetrySourceName)
                .AddProcessor(new TraceContextProcessor())
                .AddOtlpExporter(o =>
                {
                    o.Endpoint = settings.TracesEndpoint;
                    o.Protocol = OtlpExportProtocol.HttpProtobuf;
                    o.Headers = $"{settings.AuthorizationHeader},x-langfuse-ingestion-version=4";
                })
                .Build()
            : null;

    private static string Required(Func<string, string?> getEnv, string name) =>
        getEnv(name) is { } value && !string.IsNullOrWhiteSpace(value)
            ? value.Trim()
            : throw new InvalidOperationException($"{name} is not set. Set it, or set LANGFUSE_ENABLED=false.");
}
