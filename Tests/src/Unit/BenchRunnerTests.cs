namespace Markwardt.AutoSystem.Tests;

public sealed class BenchRunnerTests
{
    [Fact]
    public async Task ATaskWhoseSetupFailsIsAnErrorAndIsNotGivenToTheAgent()
    {
        Mock<IAgentService> service = new();
        List<string> commands = [];
        Mock<IProcessRunner> runner = new();
        runner.Setup(item => item.Run("sh", It.IsAny<IEnumerable<string>>(), It.IsAny<ProcessOptions?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string _, IEnumerable<string> arguments, ProcessOptions? _, CancellationToken _) =>
            {
                commands.Add(arguments.Last());
                return new ProcessResult(arguments.Last() == "prepare" ? 1 : 0, string.Empty, string.Empty);
            });
        BenchRunner bench = new(service.Object, Mock.Of<ITurnWaiter>(), runner.Object);

        BenchResult result = Assert.Single(await bench.Run([new BenchTask { Name = "t", Request = "r", Setup = "prepare", Check = "check", Cleanup = "clean" }], null, _ => { }));

        Assert.Equal("error", result.Outcome);
        Assert.Equal(["prepare", "clean"], commands);
        service.VerifyNoOtherCalls();
    }
}
