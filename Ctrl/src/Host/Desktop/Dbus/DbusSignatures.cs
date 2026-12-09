namespace Markwardt.ControlScript;

/// <summary>
/// Helpers for D-Bus type signatures.
/// </summary>
internal static class DbusSignatures
{
    extension(string signature)
    {
        /// <summary>
        /// Gets the length of the complete type that starts at a position.
        /// </summary>
        /// <param name="start">The index of the first character of the type.</param>
        /// <returns>The number of characters in the type.</returns>
        /// <exception cref="FormatException">The signature is malformed.</exception>
        public int TypeLength(int start)
        {
            if (start >= signature.Length)
            {
                throw new FormatException($"Signature '{signature}' ends where a type was expected");
            }

            char code = signature[start];
            if (code == 'a')
            {
                return 1 + signature.TypeLength(start + 1);
            }

            if (code is '(' or '{')
            {
                char close = code == '(' ? ')' : '}';
                int position = start + 1;
                while (position < signature.Length && signature[position] != close)
                {
                    position += signature.TypeLength(position);
                }

                return position >= signature.Length ? throw new FormatException($"Signature '{signature}' has an unclosed '{code}'") : position + 1 - start;
            }

            return "ybnqiuxtdsogvh".Contains(code, StringComparison.Ordinal) ? 1 : throw new FormatException($"Signature '{signature}' has the unknown type code '{code}'");
        }

        /// <summary>
        /// Splits a signature into its complete types.
        /// </summary>
        /// <returns>The types, in order.</returns>
        /// <exception cref="FormatException">The signature is malformed.</exception>
        public IReadOnlyList<string> SplitTypes()
        {
            List<string> types = [];
            int position = 0;
            while (position < signature.Length)
            {
                int length = signature.TypeLength(position);
                types.Add(signature.Substring(position, length));
                position += length;
            }

            return types;
        }

        /// <summary>
        /// Gets the types inside a structure or dictionary entry signature.
        /// </summary>
        /// <returns>The member types.</returns>
        public IReadOnlyList<string> MemberTypes()
            => signature[1..^1].SplitTypes();

        /// <summary>
        /// Tells whether a text is a valid D-Bus object path.
        /// </summary>
        /// <returns>Whether it is valid.</returns>
        public bool IsObjectPath()
            => signature == "/" || (signature.Length > 1 && signature[0] == '/' && signature[^1] != '/' && !signature.Contains("//", StringComparison.Ordinal) && signature.All(character => character == '/' || char.IsAsciiLetterOrDigit(character) || character == '_'));
    }
}
