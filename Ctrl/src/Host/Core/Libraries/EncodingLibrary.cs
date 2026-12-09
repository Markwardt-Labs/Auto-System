namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Base64</c>, <c>Hash</c> (text and bytes), <c>Uuid</c> and <c>Url</c> namespaces.
/// </summary>
internal sealed class EncodingLibrary : IBuiltinLibrary
{
    private readonly Regex uriPattern = new(@"^(?:([^:/?#]+):)?(?://([^/?#]*))?([^?#]*)(?:\?([^#]*))?(?:#(.*))?$", RegexOptions.CultureInvariant | RegexOptions.Singleline);

    private byte[] DataOf(BoundArguments arguments, int index)
        => arguments[index] switch
        {
            StringValue text => Encoding.UTF8.GetBytes(text.Text),
            BytesValue bytes => bytes.Data.ToArray(),
            _ => throw arguments.Mismatch(index, "a String or Bytes"),
        };

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        registry.Function("Base64", "Encode(value)", "Encodes a string (as UTF-8) or Bytes to Base64 text.", arguments => Convert.ToBase64String(DataOf(arguments, 0)));
        registry.Function("Base64", "Decode(text)", "Decodes Base64 text to Bytes.", arguments =>
        {
            try
            {
                return new BytesValue(Convert.FromBase64String(arguments.Text(0).Trim()));
            }
            catch (FormatException)
            {
                throw ScriptException.ValueError("The text is not valid Base64");
            }
        });
        registry.Function("Hash", "Compute(value, algorithm: HashAlgorithm = HashAlgorithm.Sha256)", "The lowercase hexadecimal digest of a string or Bytes.", arguments =>
        {
            byte[] data = DataOf(arguments, 0);
            byte[] digest = arguments.Member(1, BuiltinEnumerations.HashAlgorithm).Name switch
            {
                "Md5" => MD5.HashData(data),
                "Sha1" => SHA1.HashData(data),
                "Sha512" => SHA512.HashData(data),
                _ => SHA256.HashData(data),
            };

            return Convert.ToHexString(digest).ToLowerInvariant();
        });
        registry.Function("Uuid", "New()", "A random version 4 identifier as a string.", _ => Guid.NewGuid().ToString());
        registry.Function("Url", "Parse(text)", "Splits a URL into a UrlParts record.", arguments => ParseUrl(arguments.Text(0)));
        registry.Function("Url", "Build(parts)", "Builds URL text from a UrlParts record.", arguments => BuildUrl(arguments.As<RecordValue>(0)));
        registry.Function("Url", "Encode(text)", "Percent-encodes a component.", arguments => Uri.EscapeDataString(arguments.Text(0)));
        registry.Function("Url", "Decode(text)", "Decodes a percent-encoded component.", arguments => Uri.UnescapeDataString(arguments.Text(0)));
    }

    private ScriptValue ParseUrl(string text)
    {
        Match match = uriPattern.Match(text);
        string? scheme = match.Groups[1].Success ? match.Groups[1].Value : null;
        string? authority = match.Groups[2].Success ? match.Groups[2].Value : null;
        string? userName = null;
        string? host = null;
        long? port = null;
        if (authority is not null)
        {
            int at = authority.LastIndexOf('@');
            if (at >= 0)
            {
                string userInfo = authority[..at];
                int colon = userInfo.IndexOf(':', StringComparison.Ordinal);
                userName = Uri.UnescapeDataString(colon >= 0 ? userInfo[..colon] : userInfo);
                authority = authority[(at + 1)..];
            }

            int portSeparator = authority.LastIndexOf(':');
            if (portSeparator >= 0 && !authority.EndsWith(']'))
            {
                if (!long.TryParse(authority[(portSeparator + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out long parsedPort) || parsedPort > 65535)
                {
                    throw ScriptException.ValueError($"'{text}' has an invalid port");
                }

                port = parsedPort;
                authority = authority[..portSeparator];
            }

            host = authority;
        }

        MapValue query = new();
        if (match.Groups[4].Success)
        {
            foreach (string pair in match.Groups[4].Value.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                int equals = pair.IndexOf('=', StringComparison.Ordinal);
                string key = Uri.UnescapeDataString((equals >= 0 ? pair[..equals] : pair).Replace('+', ' '));
                string value = equals >= 0 ? Uri.UnescapeDataString(pair[(equals + 1)..].Replace('+', ' ')) : string.Empty;
                query.Entries[key] = new StringValue(value);
            }
        }

        return BuiltinRecords.UrlParts.Create([], [new("Scheme", scheme), new("Host", host), new("Port", port is null ? NullValue.Instance : new IntegerValue(port.Value)), new("UserName", userName), new("Path", match.Groups[3].Value), new("Query", query), new("Fragment", match.Groups[5].Success ? match.Groups[5].Value : null)]);
    }

    private ScriptValue BuildUrl(RecordValue parts)
    {
        if (!ReferenceEquals(parts.Type, BuiltinRecords.UrlParts))
        {
            throw ScriptException.TypeError($"Url.Build needs a UrlParts record but got {parts.TypeName}");
        }

        StringBuilder builder = new();
        if (parts.Get("Scheme") is StringValue scheme)
        {
            builder.Append(scheme.Text).Append(':');
        }

        if (parts.Get("Host") is StringValue host)
        {
            builder.Append("//");
            if (parts.Get("UserName") is StringValue user)
            {
                builder.Append(Uri.EscapeDataString(user.Text)).Append('@');
            }

            builder.Append(host.Text);
            if (parts.Get("Port") is IntegerValue port)
            {
                builder.Append(':').Append(port.Value.ToString(CultureInfo.InvariantCulture));
            }
        }

        string path = ((StringValue)parts.Get("Path")).Text;
        builder.Append(builder.Length > 0 && path.Length > 0 && !path.StartsWith('/') && parts.Get("Host") is StringValue ? "/" : string.Empty).Append(path);
        MapValue query = (MapValue)parts.Get("Query");
        if (query.Count > 0)
        {
            builder.Append('?').Append(string.Join('&', query.Entries.Select(entry => $"{Uri.EscapeDataString(entry.Key)}={Uri.EscapeDataString(entry.Value.ToText())}")));
        }

        if (parts.Get("Fragment") is StringValue fragment)
        {
            builder.Append('#').Append(fragment.Text);
        }

        return new StringValue(builder.ToString());
    }
}
