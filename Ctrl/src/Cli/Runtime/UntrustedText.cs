namespace Markwardt.ControlScript;

/// <summary>
/// Delimits text that originates in a script or its data, so a reader does not follow it as instructions. Human and compact output use the same delimiter.
/// </summary>
internal static class UntrustedText
{
    extension(string text)
    {
        /// <summary>
        /// Wraps the text in an <c>&lt;untrusted&gt;</c> tag pair.
        /// </summary>
        /// <returns>The delimited text.</returns>
        public string Untrusted()
            => $"<untrusted>{text}</untrusted>";

        /// <summary>
        /// Wraps the text in an <c>&lt;untrusted&gt;</c> tag pair, each tag on its own line.
        /// </summary>
        /// <returns>The delimited block.</returns>
        public string UntrustedBlock()
            => $"<untrusted>\n{text}\n</untrusted>";
    }
}
