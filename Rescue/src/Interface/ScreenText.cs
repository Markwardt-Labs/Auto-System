namespace Markwardt.AutoSystem.Rescue;

/// <summary>Makes text from agents and programs safe to write to a terminal.</summary>
internal static class ScreenText
{
    extension(string text)
    {
        /// <summary>Gets the text without escape sequences and control characters other than line breaks and tabs.</summary>
        public string ForScreen => string.Concat(PtyAgentLogin.StripEscapes(text).Where(character => character is '\n' or '\t' || !char.IsControl(character)));

        /// <summary>Makes one line of the text that is no longer than a length.</summary>
        /// <param name="length">The most characters.</param>
        public string OneLine(int length)
        {
            string line = text.ReplaceLineEndings(" ").ForScreen.Trim();
            return line.Length > length ? line[..length] + "..." : line;
        }
    }
}
