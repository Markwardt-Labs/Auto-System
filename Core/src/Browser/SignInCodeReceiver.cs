namespace Markwardt.AutoSystem;

/// <summary>Listens on the loopback interface for the sign-in code that the browser extension found on the vendor's page.</summary>
public interface ISignInCodeReceiver : IAsyncDisposable
{
    /// <summary>Gets the port the receiver listens on.</summary>
    int Port { get; }

    /// <summary>Completes with the first valid code that was posted.</summary>
    Task<string> Code { get; }
}

/// <inheritdoc />
public sealed partial class SignInCodeReceiver : ISignInCodeReceiver
{
    /// <summary>The port the extension in the image posts to.</summary>
    public static int DefaultPort => 47285;

    /// <summary>Starts listening.</summary>
    /// <param name="port">The port to listen on.</param>
    /// <exception cref="HttpListenerException">The port is in use.</exception>
    public static ISignInCodeReceiver Start(int? port = null)
        => new SignInCodeReceiver(port ?? DefaultPort);

    internal static bool IsCode(string text)
        => CodePattern().IsMatch(text);

    [GeneratedRegex(@"^[A-Za-z0-9_-]{16,}#[A-Za-z0-9_-]{16,}$")]
    private static partial Regex CodePattern();

    private SignInCodeReceiver(int port)
    {
        Port = port;
        listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        listener.Start();
        loop = Task.Run(Serve);
    }

    private readonly HttpListener listener = new();
    private readonly TaskCompletionSource<string> code = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly CancellationTokenSource stop = new();
    private readonly Task loop;

    /// <inheritdoc />
    public int Port { get; }

    /// <inheritdoc />
    public Task<string> Code => code.Task;

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await stop.CancelAsync();
        listener.Close();
        try
        {
            await loop;
        }
        catch (Exception exception) when (exception is HttpListenerException or ObjectDisposedException or OperationCanceledException)
        {
        }

        stop.Dispose();
    }

    private async Task Serve()
    {
        while (!stop.IsCancellationRequested)
        {
            HttpListenerContext context;
            try
            {
                context = await listener.GetContextAsync();
            }
            catch (Exception exception) when (exception is HttpListenerException or ObjectDisposedException or InvalidOperationException)
            {
                return;
            }

            using (context.Response)
            {
                context.Response.Headers["Access-Control-Allow-Origin"] = "*";
                context.Response.Headers["Access-Control-Allow-Headers"] = "*";
                if (context.Request.HttpMethod == "POST" && context.Request.Url?.AbsolutePath == "/code")
                {
                    using StreamReader reader = new(context.Request.InputStream, Encoding.UTF8);
                    string body = (await reader.ReadToEndAsync()).Trim();
                    if (IsCode(body))
                    {
                        code.TrySetResult(body);
                        context.Response.StatusCode = 204;
                        continue;
                    }

                    context.Response.StatusCode = 400;
                    continue;
                }

                context.Response.StatusCode = context.Request.HttpMethod == "OPTIONS" ? 204 : 404;
            }
        }
    }
}
