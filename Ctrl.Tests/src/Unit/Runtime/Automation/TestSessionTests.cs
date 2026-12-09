namespace Markwardt.ControlScript.Tests;

public sealed class TestSessionTests
{
    private readonly Mock<IVirtualClock> clock = new();
    private readonly Mock<IInstanceScheduler> scheduler = new();
    private readonly Mock<IInstanceRun> run = new();

    public TestSessionTests()
        => run.SetupGet(item => item.Scheduler).Returns(scheduler.Object);

    private TestSession Create(bool live = false, TimeSpan? budget = null)
        => new(clock.Object, "/shots", live, budget ?? TimeSpan.FromHours(1));

    private void Fail(string name, Exception error)
        => scheduler.Raise(item => item.Failed += null, new TaskFailure { Name = name, Error = error });

    [Fact]
    public void ItExposesWhatItWasCreatedWith()
    {
        TestSession session = Create(true, TimeSpan.FromMinutes(3));

        Assert.Same(clock.Object, session.Clock);
        Assert.Equal("/shots", session.ScreenshotDirectory);
        Assert.True(session.IsLive);
        Assert.Equal(TimeSpan.FromMinutes(3), session.VirtualBudget);
    }

    [Fact]
    public void ItIsNotLiveByDefault()
        => Assert.False(Create().IsLive);

    [Fact]
    public void ItStartsWithoutARunOrAName()
    {
        TestSession session = Create();

        Assert.Null(session.Run);
        Assert.Equal(string.Empty, session.TestName);
        Assert.False(session.IsRestartPending);
        Assert.Empty(session.UnhandledErrors);
    }

    [Fact]
    public void BeginNamesTheTest()
    {
        TestSession session = Create();

        session.Begin("Adds");

        Assert.Equal("Adds", session.TestName);
    }

    [Fact]
    public void AttachMakesTheRunCurrentAndSettlesTheClockOnItsScheduler()
    {
        TestSession session = Create();

        session.Attach(run.Object);

        Assert.Same(run.Object, session.Run);
        clock.VerifySet(item => item.Settlement = scheduler.Object);
    }

    [Fact]
    public void AttachingANewRunReplacesTheOldOne()
    {
        TestSession session = Create();
        Mock<IInstanceRun> second = new();
        second.SetupGet(item => item.Scheduler).Returns(new Mock<IInstanceScheduler>().Object);
        session.Attach(run.Object);

        session.Attach(second.Object);

        Assert.Same(second.Object, session.Run);
    }

    [Fact]
    public void RequestRestartIsPendingUntilTaken()
    {
        TestSession session = Create();

        session.RequestRestart(null);

        Assert.True(session.IsRestartPending);
        session.TakeRestart();
        Assert.False(session.IsRestartPending);
    }

    [Fact]
    public void TakeRestartWithoutValuesKeepsTheSavedStates()
    {
        TestSession session = Create();
        session.RequestRestart(null);

        (bool replace, IReadOnlyDictionary<string, ScriptValue> stored) = session.TakeRestart();

        Assert.False(replace);
        Assert.Empty(stored);
    }

    [Fact]
    public void TakeRestartWithValuesReplacesTheSavedStates()
    {
        TestSession session = Create();
        session.RequestRestart(new Dictionary<string, ScriptValue> { ["todos"] = new IntegerValue(1) });

        (bool replace, IReadOnlyDictionary<string, ScriptValue> stored) = session.TakeRestart();

        Assert.True(replace);
        Assert.Equal(1, ((IntegerValue)stored["todos"]).Value);
    }

    [Fact]
    public void TakeRestartClearsTheValues()
    {
        TestSession session = Create();
        session.RequestRestart(new Dictionary<string, ScriptValue> { ["a"] = NullValue.Instance });
        session.TakeRestart();

        (bool replace, _) = session.TakeRestart();

        Assert.False(replace);
    }

    [Fact]
    public void TheLastRestartRequestWins()
    {
        TestSession session = Create();
        session.RequestRestart(new Dictionary<string, ScriptValue> { ["a"] = NullValue.Instance });
        session.RequestRestart(null);

        (bool replace, _) = session.TakeRestart();

        Assert.False(replace);
    }

    [Fact]
    public void UnhandledScriptErrorsAreCollectedWithTheirKind()
    {
        TestSession session = Create();
        session.Attach(run.Object);

        Fail("on Click", ScriptException.ValueError("bad value"));

        Assert.Equal("on Click: ValueError: bad value", Assert.Single(session.UnhandledErrors));
    }

    [Fact]
    public void UnhandledNativeErrorsAreCollectedWithTheirMessage()
    {
        TestSession session = Create();
        session.Attach(run.Object);

        Fail("timer", new InvalidOperationException("broken"));

        Assert.Equal("timer: broken", Assert.Single(session.UnhandledErrors));
    }

    [Fact]
    public void CancellationsAreNotErrors()
    {
        TestSession session = Create();
        session.Attach(run.Object);

        Fail("a", new OperationCanceledException());
        Fail("b", ScriptException.CancelledError("cancelled"));

        Assert.Empty(session.UnhandledErrors);
    }

    [Fact]
    public void ExitAndRestartSignalsAreNotErrors()
    {
        TestSession session = Create();
        session.Attach(run.Object);

        Fail("a", new ExitRequestedException(3));
        Fail("b", new TestRestartException());

        Assert.Empty(session.UnhandledErrors);
    }

    [Fact]
    public void TheFailureOfTheTestBodyItselfIsNotUnhandled()
    {
        TestSession session = Create();
        session.Attach(run.Object);
        session.Begin("Adds");

        Fail("test Adds", ScriptException.AssertionError("x"));
        Fail("test Other", ScriptException.AssertionError("y"));

        Assert.Single(session.UnhandledErrors);
    }

    [Fact]
    public void ErrorsAccumulateInOrder()
    {
        TestSession session = Create();
        session.Attach(run.Object);

        Fail("a", ScriptException.ValueError("1"));
        Fail("b", ScriptException.ValueError("2"));

        Assert.Equal(2, session.UnhandledErrors.Count);
        Assert.EndsWith("1", session.UnhandledErrors[0]);
    }

    [Fact]
    public void ErrorsBeforeAttachAreNotObserved()
    {
        TestSession session = Create();

        Fail("a", ScriptException.ValueError("1"));

        Assert.Empty(session.UnhandledErrors);
    }
}
