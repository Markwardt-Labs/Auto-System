namespace Markwardt.ControlScript;

/// <summary>
/// The command line arguments do not fit the parameters of <c>Main</c>; the message is shown with the usage text.
/// </summary>
/// <param name="message">What is wrong with the arguments.</param>
internal sealed class CommandLineException(string message) : Exception(message);
