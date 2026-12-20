using UnderCover.Shared;
using Xunit;

namespace UnderCover.Agent.Tests;

public class EnvLoaderTests
{
    [Fact]
    public void Load_ReadsTheNearestEnvFile()
    {
        var tempDir = Directory.CreateTempSubdirectory("undercover-env-");
        var subDir = tempDir.CreateSubdirectory("nested");
        var envFile = Path.Combine(tempDir.FullName, ".env");
        var key = $"UNDERCOVER_AGENT_TEST_{Guid.NewGuid():N}";
        try
        {
            File.WriteAllText(envFile, $"# comment\n\ninvalidline\n{key}=\"world\"\n");
            EnvLoader.Load(subDir.FullName);
            Assert.Equal("world", Environment.GetEnvironmentVariable(key));
        }
        finally
        {
            Environment.SetEnvironmentVariable(key, null);
            tempDir.Delete(true);
        }
    }
}
