namespace Markwardt.AutoSystem;

/// <summary>The tool that lets the agent use web pages.</summary>
public sealed class BrowserTools(IAgentBrowser browser) : IAgentToolSource
{
    /// <inheritdoc />
    public IReadOnlyList<PromptTool> Create(string session)
        =>
        [
            PromptTool.Create<BrowserInput, BrowserOutput>(
                "browser",
                "Uses web pages in a browser window of your own that the user can see (it is not the user's browser and is signed in to nothing until the user signs in there). Actions: open (url), tabs, read (the page's text and numbered elements), click (element), type (element, text, submit), script (text: JavaScript), screenshot (path), close. Use read before click or type.",
                async (input, cancellation) => new BrowserOutput(await Act(input, session, cancellation))),
        ];

    private async Task<string> Act(BrowserInput input, string session, CancellationToken cancellation)
    {
        try
        {
            switch (input.Action.Trim().ToLowerInvariant())
            {
                case "open":
                    return await browser.Open(input.Url ?? throw new InvalidOperationException("open needs a url."), input.NewTab ?? false, session, cancellation);
                case "tabs":
                    return await browser.Tabs(session, cancellation);
                case "read":
                    return await browser.Read(input.Tab, session, cancellation);
                case "click":
                    return await browser.Evaluate($"(() => {{ const e = {Find(input)}; if (!e) return 'There is no such element; read the page again.'; e.scrollIntoView({{ block: 'center' }}); e.click(); return 'Clicked.'; }})()", input.Tab, session, cancellation);
                case "type":
                    string text = JsonSerializer.Serialize(input.Text ?? string.Empty);
                    string submit = input.Submit == true ? "true" : "false";
                    return await browser.Evaluate($"(() => {{ const e = {Find(input)}; if (!e) return 'There is no such element; read the page again.'; e.focus(); if (e.isContentEditable) {{ e.textContent = {text}; }} else {{ const set = Object.getOwnPropertyDescriptor(Object.getPrototypeOf(e), 'value')?.set; if (set) set.call(e, {text}); else e.value = {text}; }} e.dispatchEvent(new Event('input', {{ bubbles: true }})); e.dispatchEvent(new Event('change', {{ bubbles: true }})); if ({submit}) {{ const k = {{ key: 'Enter', code: 'Enter', keyCode: 13, bubbles: true, cancelable: true }}; if (e.dispatchEvent(new KeyboardEvent('keydown', k)) && e.form) e.form.requestSubmit(); e.dispatchEvent(new KeyboardEvent('keyup', k)); }} return 'Typed.'; }})()", input.Tab, session, cancellation);
                case "script":
                    return await browser.Evaluate(input.Text ?? throw new InvalidOperationException("script needs text."), input.Tab, session, cancellation);
                case "screenshot":
                    string path = input.Path ?? throw new InvalidOperationException("screenshot needs a path.");
                    await browser.Screenshot(path, input.Tab, session, cancellation);
                    return "Saved " + path;
                case "close":
                    await browser.CloseTab(input.Tab, session, cancellation);
                    return "Closed.";
                default:
                    return "The actions are open, tabs, read, click, type, script, screenshot and close.";
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            return exception.Message;
        }
    }

    private string Find(BrowserInput input)
        => $"document.querySelector('[data-agent-ref=\"{input.Element ?? throw new InvalidOperationException("click and type need an element.")}\"]')";
}
