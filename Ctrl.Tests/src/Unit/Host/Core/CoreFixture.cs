namespace Markwardt.ControlScript.Tests;

internal sealed class CoreFixture
{
    public CoreFixture(DateTimeOffset? now = null, string timeZone = "UTC")
    {
        Zone = TimeZoneInfo.FindSystemTimeZoneById(timeZone);
        Current = now ?? new DateTimeOffset(2026, 11, 21, 14, 30, 5, 250, TimeSpan.Zero);
        Clock.SetupGet(clock => clock.Now).Returns(() => TimeZoneInfo.ConvertTime(Current, Zone));
        Clock.SetupGet(clock => clock.TimeZone).Returns(Zone);
        Clock.SetupGet(clock => clock.Monotonic).Returns(TimeSpan.FromSeconds(42));
        Clock.Setup(clock => clock.Sleep(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>())).Returns(ValueTask.CompletedTask);
        Output.Setup(output => output.Print(It.IsAny<string>(), It.IsAny<CancellationToken>())).Callback<string, CancellationToken>((line, _) => Printed.Add(line)).Returns(ValueTask.CompletedTask);
        PathContext.SetupGet(context => context.WorkingDirectory).Returns("/work/project");
        PathContext.SetupGet(context => context.HomeDirectory).Returns("/home/user");
        PathContext.Setup(context => context.ResolveSymbolicLinks(It.IsAny<string>())).Returns<string>(path => path);
        Registry = new IBuiltinRegistry.Factory().Create();
        Operations = new ValueOperations(Registry);
        new CoreLibraries(Operations, Clock.Object, Output.Object, PathContext.Object).Register(Registry);
    }

    public Mock<IClock> Clock { get; } = new();

    public Mock<IOutput> Output { get; } = new();

    public Mock<IPathContext> PathContext { get; } = new();

    public List<string> Printed { get; } = [];

    public TimeZoneInfo Zone { get; }

    public DateTimeOffset Current { get; set; }

    public IBuiltinRegistry Registry { get; }

    public ValueOperations Operations { get; }

    public async Task<ScriptValue> Call(string owner, string name, params ScriptValue[] arguments)
        => await Call(owner, name, CallArguments.Of(arguments));

    public async Task<ScriptValue> Call(string owner, string name, CallArguments arguments)
    {
        BuiltinFunction function = Registry.FindFunction(owner, name) ?? throw new InvalidOperationException($"{owner}.{name} is not registered");
        return await function.Invoke(null, arguments);
    }

    public async Task<ScriptValue> Global(string name, params ScriptValue[] arguments)
        => await Call(string.Empty, name, arguments);

    public async Task<ScriptValue> Method(ScriptValue receiver, string name, params ScriptValue[] arguments)
        => await Operations.CallMethod(receiver, name, CallArguments.Of(arguments));

    public async Task<ScriptValue> Method(ScriptValue receiver, string name, CallArguments arguments)
        => await Operations.CallMethod(receiver, name, arguments);

    public ScriptValue Property(ScriptValue receiver, string name)
        => Operations.GetMember(receiver, name);
}
