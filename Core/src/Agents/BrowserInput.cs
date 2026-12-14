namespace Markwardt.AutoSystem;

/// <summary>Input of the browser tool.</summary>
/// <param name="Action">open, tabs, read, click, type, script, screenshot or close.</param>
/// <param name="Url">For open: the address.</param>
/// <param name="NewTab">For open: whether to use a new tab.</param>
/// <param name="Tab">The tab number as tabs lists it; the last one used when left out.</param>
/// <param name="Element">For click and type: the number of the element as read lists it.</param>
/// <param name="Text">For type: what to type. For script: a JavaScript expression.</param>
/// <param name="Submit">For type: whether to send the form afterwards, as Enter does.</param>
/// <param name="Path">For screenshot: the PNG file to write, such as /tmp/page.png.</param>
public sealed record BrowserInput(string Action, string? Url = null, bool? NewTab = null, int? Tab = null, int? Element = null, string? Text = null, bool? Submit = null, string? Path = null);
