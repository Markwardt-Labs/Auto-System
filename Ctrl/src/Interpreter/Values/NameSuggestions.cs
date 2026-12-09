namespace Markwardt.ControlScript;

/// <summary>
/// Nearest-name lookup used for "did you mean" messages and analyzer suggestions.
/// </summary>
internal static class NameSuggestions
{
    private static int Distance(string first, string second)
    {
        if (Math.Min(first.Length, second.Length) >= 3 && (first.StartsWith(second, StringComparison.Ordinal) || second.StartsWith(first, StringComparison.Ordinal)))
        {
            return 1;
        }

        int[] previous = new int[second.Length + 1];
        int[] current = new int[second.Length + 1];
        for (int column = 0; column <= second.Length; column++)
        {
            previous[column] = column;
        }

        for (int row = 1; row <= first.Length; row++)
        {
            current[0] = row;
            for (int column = 1; column <= second.Length; column++)
            {
                int cost = first[row - 1] == second[column - 1] ? 0 : 1;
                current[column] = Math.Min(Math.Min(current[column - 1] + 1, previous[column] + 1), previous[column - 1] + cost);
            }

            (previous, current) = (current, previous);
        }

        return previous[second.Length];
    }

    extension(IEnumerable<string> candidates)
    {
        /// <summary>
        /// Finds the candidates closest to a misspelled name, best first.
        /// </summary>
        /// <param name="name">The name that was written.</param>
        /// <param name="count">The most suggestions to return.</param>
        /// <returns>Candidates within a small edit distance, ignoring case; empty when nothing is close.</returns>
        public IReadOnlyList<string> Nearest(string name, int count = 3)
        {
            int limit = Math.Max(2, name.Length / 3);
            return [.. candidates
                .Distinct(StringComparer.Ordinal)
                .Select(candidate => (Candidate: candidate, Distance: Distance(name.ToLowerInvariant(), candidate.ToLowerInvariant())))
                .Where(pair => pair.Distance <= limit)
                .OrderBy(pair => pair.Distance)
                .ThenBy(pair => pair.Candidate, StringComparer.Ordinal)
                .Take(count)
                .Select(pair => pair.Candidate)];
        }

        /// <summary>
        /// Formats a suggestion suffix such as <c> Did you mean 'Trim'?</c>, or an empty string when nothing is close.
        /// </summary>
        /// <param name="name">The name that was written.</param>
        /// <returns>The suffix.</returns>
        public string DidYouMean(string name)
        {
            IReadOnlyList<string> near = candidates.Nearest(name);
            return near.Count == 0 ? string.Empty : $" Did you mean {string.Join(" or ", near.Select(item => $"'{item}'"))}?";
        }
    }
}
