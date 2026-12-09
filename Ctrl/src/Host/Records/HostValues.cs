namespace Markwardt.ControlScript;

/// <summary>
/// Conversions shared by the host libraries between C# values and script values.
/// </summary>
internal static class HostValues
{
    extension(MapValue map)
    {
        /// <summary>
        /// Converts a string-valued map (headers, environment, query) to a dictionary of text.
        /// </summary>
        /// <returns>The dictionary.</returns>
        public Dictionary<string, string> ToTextMap()
            => map.Entries.ToDictionary(pair => pair.Key, pair => pair.Value.ToText(), StringComparer.Ordinal);
    }

    extension(IEnumerable<KeyValuePair<string, string>> pairs)
    {
        /// <summary>
        /// Converts text pairs to a map value.
        /// </summary>
        /// <returns>The map.</returns>
        public MapValue ToMapValue()
            => MapValue.Of(pairs.Select(pair => new KeyValuePair<string, ScriptValue>(pair.Key, new StringValue(pair.Value))));
    }
}
