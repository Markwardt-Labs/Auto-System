namespace Markwardt.ControlScript;

/// <summary>
/// Parses the signature notation used to register built-ins: <c>Name(first, second = 5, ...rest, optional?)</c>.
/// </summary>
internal static class BuiltinSignature
{
    private static List<string> SplitTopLevel(string text)
    {
        List<string> parts = [];
        StringBuilder current = new();
        int depth = 0;
        bool quoted = false;
        for (int index = 0; index < text.Length; index++)
        {
            char character = text[index];
            if (quoted)
            {
                current.Append(character);
                if (character == '\\' && index + 1 < text.Length)
                {
                    current.Append(text[++index]);
                }
                else if (character == '"')
                {
                    quoted = false;
                }

                continue;
            }

            switch (character)
            {
                case '"':
                    quoted = true;
                    current.Append(character);
                    break;
                case '[' or '(':
                    depth++;
                    current.Append(character);
                    break;
                case ']' or ')':
                    depth--;
                    current.Append(character);
                    break;
                case ',' when depth == 0:
                    parts.Add(current.ToString());
                    current.Clear();
                    break;
                default:
                    current.Append(character);
                    break;
            }
        }

        parts.Add(current.ToString());
        return parts;
    }

    private static ScriptValue ParseLiteral(string text)
    {
        if (text == "null")
        {
            return NullValue.Instance;
        }

        if (text is "true" or "false")
        {
            return ConditionValue.Of(text == "true");
        }

        if (text == "[]")
        {
            return new ListValue();
        }

        if (text.StartsWith('"'))
        {
            return new TextValue(text[1..^1].Replace("\\\"", "\"", StringComparison.Ordinal).Replace("\\n", "\n", StringComparison.Ordinal).Replace("\\\\", "\\", StringComparison.Ordinal));
        }

        if (long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long integer))
        {
            return new IntegerValue(integer);
        }

        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double number))
        {
            return new NumberValue(number);
        }

        if (DurationValue.TryParse(text, out DurationValue? duration))
        {
            return duration;
        }

        int dot = text.IndexOf('.', StringComparison.Ordinal);
        EnumerationType? enumeration = dot > 0 ? BuiltinEnumerations.Find(text[..dot]) : null;
        return enumeration?.Find(text[(dot + 1)..]) ?? throw new InvalidOperationException($"Unsupported default value '{text}' in a built-in signature");
    }

    extension(string signature)
    {
        /// <summary>
        /// Parses a signature into a name and parameters. A parameter may carry a type, <c>name: Type = default</c> or <c>name?: Type</c>. Defaults are literals: <c>null</c>, <c>true</c>, <c>false</c>, numbers, strings, <c>[]</c>, durations such as <c>5Seconds</c> and enumeration members such as <c>TimeFormat.DateTime</c>. Parameters after a rest parameter can only be passed by name.
        /// </summary>
        /// <returns>The function name and its parameters.</returns>
        public (string Name, IReadOnlyList<BuiltinParameter> Parameters) ParseSignature()
        {
            int open = signature.IndexOf('(', StringComparison.Ordinal);
            if (open < 0 || !signature.EndsWith(')'))
            {
                return (signature, []);
            }

            string name = signature[..open];
            List<BuiltinParameter> parameters = [];
            bool afterRest = false;
            foreach (string part in SplitTopLevel(signature[(open + 1)..^1]))
            {
                string text = part.Trim();
                if (text.Length == 0)
                {
                    continue;
                }

                if (text.StartsWith("**", StringComparison.Ordinal))
                {
                    parameters.Add(new BuiltinParameter { Name = text[2..], IsNamedCollector = true });
                    continue;
                }

                bool rest = text.StartsWith("...", StringComparison.Ordinal);
                string body = rest ? text[3..] : text;
                int equals = body.IndexOf('=', StringComparison.Ordinal);
                string left = (equals >= 0 ? body[..equals] : body).Trim();
                ScriptValue? defaultValue = equals >= 0 ? ParseLiteral(body[(equals + 1)..].Trim()) : null;
                int colon = left.IndexOf(':', StringComparison.Ordinal);
                string parameterName = colon >= 0 ? left[..colon].Trim() : left;
                string? typeName = colon >= 0 ? left[(colon + 1)..].Trim() : null;
                bool isOptional = equals < 0 && parameterName.EndsWith('?');
                if (isOptional)
                {
                    parameterName = parameterName[..^1];
                }

                parameters.Add(new BuiltinParameter { Name = parameterName, TypeName = typeName, Default = defaultValue, IsOptional = isOptional, IsRest = rest, IsNamedOnly = afterRest && !rest });
                afterRest |= rest;
            }

            return (name, parameters);
        }
    }
}
