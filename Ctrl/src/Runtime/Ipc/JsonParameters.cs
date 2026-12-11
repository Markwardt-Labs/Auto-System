namespace Markwardt.ControlScript;

/// <summary>
/// Typed reads of the named parameters of a request that fail with <c>InvalidParams</c>.
/// </summary>
internal static class JsonParameters
{
    extension(JsonObject parameters)
    {
        /// <summary>
        /// Reads a required string parameter.
        /// </summary>
        /// <param name="name">The parameter name.</param>
        /// <returns>The value.</returns>
        /// <exception cref="IpcException">The parameter is missing or not a string.</exception>
        public string RequiredString(string name)
            => parameters.OptionalString(name) ?? throw Invalid($"The parameter '{name}' is required");

        /// <summary>
        /// Reads an optional string parameter.
        /// </summary>
        /// <param name="name">The parameter name.</param>
        /// <returns>The value, or null when absent or null.</returns>
        /// <exception cref="IpcException">The parameter is not a string.</exception>
        public string? OptionalString(string name)
            => parameters[name] switch
            {
                null => null,
                JsonValue value when value.GetValueKind() == JsonValueKind.String => value.GetValue<string>(),
                JsonValue value when value.GetValueKind() == JsonValueKind.Null => null,
                _ => throw Invalid($"The parameter '{name}' must be a string"),
            };

        /// <summary>
        /// Reads a boolean parameter.
        /// </summary>
        /// <param name="name">The parameter name.</param>
        /// <returns>The value, false when absent.</returns>
        /// <exception cref="IpcException">The parameter is not a boolean.</exception>
        public bool Flag(string name)
            => parameters[name] switch
            {
                null => false,
                JsonValue value when value.GetValueKind() is JsonValueKind.True or JsonValueKind.False => value.GetValue<bool>(),
                JsonValue value when value.GetValueKind() == JsonValueKind.Null => false,
                _ => throw Invalid($"The parameter '{name}' must be a condition"),
            };

        /// <summary>
        /// Reads an optional integer parameter.
        /// </summary>
        /// <param name="name">The parameter name.</param>
        /// <returns>The value, or null.</returns>
        /// <exception cref="IpcException">The parameter is not an integer.</exception>
        public int? OptionalInteger(string name)
            => parameters[name] switch
            {
                null => null,
                JsonValue value when value.GetValueKind() == JsonValueKind.Number && value.TryGetValue(out int number) => number,
                JsonValue value when value.GetValueKind() == JsonValueKind.Null => null,
                _ => throw Invalid($"The parameter '{name}' must be an integer"),
            };

        /// <summary>
        /// Reads a parameter that is an array of strings.
        /// </summary>
        /// <param name="name">The parameter name.</param>
        /// <returns>The strings, empty when absent.</returns>
        /// <exception cref="IpcException">The parameter is not an array of strings.</exception>
        public IReadOnlyList<string> Strings(string name)
            => parameters[name] switch
            {
                null => [],
                JsonArray array when array.All(item => item is JsonValue value && value.GetValueKind() == JsonValueKind.String) => [.. array.Select(item => item!.GetValue<string>())],
                JsonValue value when value.GetValueKind() == JsonValueKind.Null => [],
                _ => throw Invalid($"The parameter '{name}' must be an array of strings"),
            };

        /// <summary>
        /// Reads a parameter that is an array of arbitrary JSON values.
        /// </summary>
        /// <param name="name">The parameter name.</param>
        /// <returns>The values, empty when absent.</returns>
        /// <exception cref="IpcException">The parameter is not an array.</exception>
        public IReadOnlyList<JsonNode?> Values(string name)
            => parameters[name] switch
            {
                null => [],
                JsonArray array => [.. array.Select(item => item?.DeepClone())],
                JsonValue value when value.GetValueKind() == JsonValueKind.Null => [],
                _ => throw Invalid($"The parameter '{name}' must be an array"),
            };
    }

    private static IpcException Invalid(string message)
        => new(IpcErrorCode.InvalidParams, message, "ValueError");
}
