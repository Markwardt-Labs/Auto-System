#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the host layer runs on

namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Http</c> namespace.
/// </summary>
/// <param name="accessor">Finds the calling instance.</param>
/// <param name="fetcher">Sends requests.</param>
/// <param name="json">The Json format.</param>
internal sealed class HttpLibrary(IInstanceContextAccessor accessor, IHttpFetcher fetcher, IJsonFormat json) : IBuiltinLibrary
{
    private readonly string bodyOptions = "body = null, jsonBody = null, formFields = null, headers = null, query = null, timeout = 30Seconds, throwOnFailure = false, allowLocal = false, maximumBytes = 64000000";

    private Uri BuildUrl(string text, ScriptValue query)
    {
        if (!Uri.TryCreate(text, UriKind.Absolute, out Uri? url))
        {
            throw ScriptException.ValueError($"'{text}' is not an absolute URL");
        }

        if (query is not MapValue map || map.Count == 0)
        {
            return url;
        }

        UriBuilder builder = new(url);
        string added = string.Join('&', map.Entries.Select(pair => $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value.ToText())}"));
        builder.Query = builder.Query.Length > 1 ? builder.Query[1..] + "&" + added : added;
        return builder.Uri;
    }

    private Dictionary<string, string> Headers(BoundArguments arguments, int index)
        => arguments.IsNull(index) ? [] : arguments.As<MapValue>(index).ToTextMap();

    private TimeSpan? Timeout(BoundArguments arguments, int index)
        => arguments.IsNull(index) ? null : arguments.As<DurationValue>(index).ToTimeSpan();

    private ScriptValue Response(HttpResult result)
        => HostRecords.HttpResponse.Create([result.Success, result.Status, result.Headers.ToMapValue(), result.Text(), new BytesValue(result.Body.Span)], []);

    private ScriptException Failure(HttpResult result)
        => ScriptException.NetworkError($"The server answered with status {result.Status}", Response(result));

    private async ValueTask<ScriptValue> Execute(string method, BoundArguments arguments, int urlIndex, int bodyIndex, CancellationToken cancellation = default)
    {
        accessor.Current.Permissions.Require("Network", "Making an HTTP request");
        ReadOnlyMemory<byte>? body = null;
        string? contentType = null;
        Dictionary<string, string> headers = Headers(arguments, bodyIndex + 3);
        int given = (arguments.IsNull(bodyIndex) ? 0 : 1) + (arguments.IsProvided(bodyIndex + 1) ? 1 : 0) + (arguments.IsNull(bodyIndex + 2) ? 0 : 1);
        if (given > 1)
        {
            throw ScriptException.ValueError("Give only one of body, jsonBody and formFields");
        }

        if (!arguments.IsNull(bodyIndex))
        {
            body = arguments[bodyIndex] switch
            {
                TextValue text => Encoding.UTF8.GetBytes(text.Text),
                BytesValue bytes => bytes.Data,
                _ => throw arguments.Mismatch(bodyIndex, "Text or Bytes"),
            };
        }
        else if (arguments.IsProvided(bodyIndex + 1))
        {
            body = Encoding.UTF8.GetBytes(json.Serialize(arguments[bodyIndex + 1]));
            contentType = "application/json";
        }
        else if (!arguments.IsNull(bodyIndex + 2))
        {
            body = Encoding.UTF8.GetBytes(string.Join('&', arguments.As<MapValue>(bodyIndex + 2).Entries.Select(pair => $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value.ToText())}")));
            contentType = "application/x-www-form-urlencoded";
        }

        HttpRequestSpec spec = new()
        {
            Method = method,
            Url = BuildUrl(arguments.Text(urlIndex), arguments[bodyIndex + 4]),
            Headers = headers,
            Body = body,
            ContentType = contentType,
            Timeout = Timeout(arguments, bodyIndex + 5),
            AllowLocal = arguments.Condition(bodyIndex + 7),
            MaximumBytes = arguments.Integer(bodyIndex + 8),
        };
        HttpResult result = await fetcher.Send(spec, null, cancellation);
        return arguments.Condition(bodyIndex + 6) && !result.Success ? throw Failure(result) : Response(result);
    }

    private async ValueTask<ScriptValue> ExecuteGet(BoundArguments arguments, CancellationToken cancellation = default)
    {
        accessor.Current.Permissions.Require("Network", "Making an HTTP request");
        HttpRequestSpec spec = new()
        {
            Method = "GET",
            Url = BuildUrl(arguments.Text(0), arguments[2]),
            Headers = Headers(arguments, 1),
            Timeout = Timeout(arguments, 3),
            AllowLocal = arguments.Condition(5),
            MaximumBytes = arguments.Integer(6),
        };
        HttpResult result = await fetcher.Send(spec, null, cancellation);
        return arguments.Condition(4) && !result.Success ? throw Failure(result) : Response(result);
    }

    private async ValueTask<ScriptValue> Download(BoundArguments arguments, CancellationToken cancellation = default)
    {
        IInstanceContext context = accessor.Current;
        context.Permissions.Require("Network", "Downloading");
        string path = Path.GetFullPath(arguments.Text(1), context.WorkingDirectory);
        context.Permissions.RequireWrite(path, "Downloading to");
        bool overwrite = arguments.Condition(4);
        if ((Path.Exists(path) || new FileInfo(path).LinkTarget is not null) && !overwrite)
        {
            throw ScriptException.InputOutputError($"Cannot download to '{path}': the file exists (pass overwrite: true)", MapValue.Of([new("Path", path), new("Operation", "download")]));
        }

        string directory = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(directory);
        string temporary = Path.Combine(directory, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.download");
        FileStream? stream = null;
        try
        {
            HttpRequestSpec spec = new()
            {
                Method = "GET",
                Url = BuildUrl(arguments.Text(0), NullValue.Instance),
                Headers = Headers(arguments, 2),
                Timeout = Timeout(arguments, 3),
                AllowLocal = arguments.Condition(6),
                MaximumBytes = arguments.Integer(5),
            };
            HttpResult result = await fetcher.Send(spec, status =>
            {
                if (status is < 200 or > 299)
                {
                    return null;
                }

                stream = new FileStream(temporary, new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None, UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite });
                return stream;
            }, cancellation);
            if (!result.Success)
            {
                throw Failure(result);
            }

            if (stream is not null)
            {
                await stream.DisposeAsync();
                stream = null;
            }

            File.Move(temporary, path, overwrite);
            return path;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw ScriptException.InputOutputError($"Cannot download to '{path}': {exception.Message}", MapValue.Of([new("Path", path), new("Operation", "download")]));
        }
        finally
        {
            if (stream is not null)
            {
                await stream.DisposeAsync();
            }

            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        string owner = "Http";
        registry.Register(HostRecords.HttpResponse);
        registry.FunctionTask(owner, "Get(url, headers = null, query = null, timeout = 30Seconds, throwOnFailure = false, allowLocal = false, maximumBytes = 64000000)", "Gets a URL and returns an HttpResponse.", ExecuteGet, true, "Network");
        registry.FunctionTaskSlot(owner, $"Post(url, {bodyOptions})", "Posts to a URL and returns an HttpResponse.", async (arguments, cancellation) =>
            await Execute("POST", arguments, 0, 1, cancellation), true, "Network");
        registry.FunctionTaskSlot(owner, $"Send(method, url, {bodyOptions})", "Sends a request with any HttpMethod and returns an HttpResponse.", async (arguments, cancellation) =>
            await Execute(arguments.Member(0, BuiltinEnumerations.Find("HttpMethod")!).Name.ToUpperInvariant(), arguments, 1, 2, cancellation), true, "Network");
        registry.FunctionTaskSlot(owner, "GetJson(url, headers = null, query = null, timeout = 30Seconds, allowLocal = false, maximumBytes = 64000000)", "Gets a URL and parses its Json body; any non-success status is a NetworkError.", async (arguments, cancellation) =>
        {
            accessor.Current.Permissions.Require("Network", "Making an HTTP request");
            HttpRequestSpec spec = new()
            {
                Method = "GET",
                Url = BuildUrl(arguments.Text(0), arguments[2]),
                Headers = Headers(arguments, 1),
                Timeout = Timeout(arguments, 3),
                AllowLocal = arguments.Condition(4),
                MaximumBytes = arguments.Integer(5),
            };
            HttpResult result = await fetcher.Send(spec, null, cancellation);
            return result.Success ? json.Parse(result.Text()) : throw Failure(result);
        }, true, "Network");
        registry.FunctionTask(owner, "Download(url, path, headers = null, timeout = null, overwrite = false, maximumBytes = 1000000000, allowLocal = false)", "Streams a URL to a temporary file and renames it into place; returns the path.", Download, true, "Network");
    }
}
