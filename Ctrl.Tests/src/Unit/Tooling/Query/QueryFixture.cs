namespace Markwardt.ControlScript.Tests;

/// <summary>
/// A small two-file project for the query tests: a main file with a record, states, a function and a window, and a second file that imports from it.
/// </summary>
internal sealed class QueryFixture
{
    public static readonly string Main = """
        /// A todo item.
        record TodoItem
          Identifier: Integer key
          Description: String
          Done: Boolean = false

        enumeration Page
          Overview
          Details

        state todos: List<TodoItem> = [] persisted
        state draft = ""
        state page = Page.Overview
        derive remaining = todos.Where(!_.Done).Length

        /// Adds the draft.
        function Add(description: String, done = false)
          if description == "" then return
          todos.Add(TodoItem(Identifier: 1, Description: description, Done: done))
          draft = ""

        function Show()
          match page
            Page.Overview => Print(1)
            Page.Details => Print(2)

        window MainWindow
          Title: "Todos"
          Input
            Name: DraftInput
            Value <=> draft
          Button "Add" => Add(draft)
          Text "{remaining} left"
        """ + "\n";

    public static readonly string Other = "import Add, TodoItem, Page from \"Main.ctrl\"\n\nfunction Main()\n  Add(\"x\", done: true)\n  constant item = TodoItem(Identifier: 2, Description: \"x\")\n  Print(item.Done, Page.Details)\n";

    public QueryFixture()
    {
        Fixture.Source.Add("/app/Main.ctrl", Main);
        Fixture.Source.Add("/app/Other.ctrl", Other);
    }

    public ToolingFixture Fixture { get; } = new();

    public IToolingServices Tools => Fixture.Tools;
}
