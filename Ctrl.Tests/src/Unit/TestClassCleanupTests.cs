namespace Markwardt.ControlScript.Tests;

public sealed class TestClassCleanupTests
{
    [Fact]
    public void NoTestClassReliesOnACleanupThatXunitNeverCalls()
    {
        string[] ignored =
        [
            .. typeof(TestClassCleanupTests).Assembly.GetTypes()
                .Where(type => type.IsPublic && type.GetMethods().Any(method => method.GetCustomAttributes(typeof(FactAttribute), true).Length > 0))
                .Where(type => type.IsAssignableTo(typeof(IAsyncDisposable)) && !type.IsAssignableTo(typeof(IAsyncLifetime)) && !type.IsAssignableTo(typeof(IDisposable)))
                .Select(type => type.Name),
        ];

        Assert.True(ignored.Length == 0, "xUnit 2 never calls IAsyncDisposable on a test class; implement IAsyncLifetime instead: " + string.Join(", ", ignored));
    }
}
