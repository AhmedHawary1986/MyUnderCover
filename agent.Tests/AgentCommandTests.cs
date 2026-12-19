using Xunit;

namespace UnderCover.Agent.Tests;

public class AgentCommandTests
{
    [Fact]
    public void Parse_ReadsTheThreeCommands()
    {
        Assert.Equal(new AgentCommand(null, null), AgentCommand.Parse([]));
        Assert.Equal(new AgentCommand(null, 5), AgentCommand.Parse(["--cap", "5"]));
        Assert.Equal(new AgentCommand("CLM-1001", null), AgentCommand.Parse(["CLM-1001"]));
    }

    [Theory]
    [InlineData("--cap", "0")]
    [InlineData("--cap", "abc")]
    [InlineData("--cap")]
    [InlineData("--cap", "5", "CLM-1001")]
    [InlineData("CLM-1001", "--cap", "5")]
    public void Parse_RefusesAnythingElse(params string[] args) => Assert.Null(AgentCommand.Parse(args));
}
