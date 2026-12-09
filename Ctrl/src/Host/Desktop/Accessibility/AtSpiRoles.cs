namespace Markwardt.ControlScript;

/// <summary>
/// Maps AT-SPI role numbers to <c>AccessibleRole</c> members and reads AT-SPI state bits.
/// </summary>
internal interface IAtSpiRoles
{
    /// <summary>
    /// Maps an AT-SPI role number to an <c>AccessibleRole</c> member name.
    /// </summary>
    /// <param name="role">The <c>AtspiRole</c> number.</param>
    /// <returns>The member name, or <see langword="null" /> for a role the language does not name.</returns>
    string? Map(uint role);

    /// <summary>
    /// Tells whether an AT-SPI role is a password field.
    /// </summary>
    /// <param name="role">The <c>AtspiRole</c> number.</param>
    /// <returns>Whether it is a password field.</returns>
    bool IsPassword(uint role);

    /// <summary>
    /// Tells whether a state is set in the two-word state set <c>GetState</c> returns.
    /// </summary>
    /// <param name="states">The state words.</param>
    /// <param name="state">The <c>AtspiStateType</c> number.</param>
    /// <returns>Whether the state is set.</returns>
    bool HasState(IReadOnlyList<uint> states, int state);

    /// <summary>
    /// Gets the AT-SPI role numbers that map to an <c>AccessibleRole</c> member.
    /// </summary>
    /// <param name="member">The member name.</param>
    /// <returns>The numbers.</returns>
    IReadOnlyList<uint> RolesOf(string member);
}

/// <inheritdoc />
internal sealed class AtSpiRoles : IAtSpiRoles
{
    private readonly Dictionary<uint, string> roles = new()
    {
        [23] = "Window",
        [69] = "Window",
        [16] = "Dialog",
        [19] = "Dialog",
        [2] = "Dialog",
        [36] = "Dialog",
        [43] = "Button",
        [62] = "Button",
        [7] = "CheckBox",
        [44] = "RadioButton",
        [61] = "TextField",
        [79] = "TextField",
        [40] = "TextField",
        [52] = "TextField",
        [29] = "Label",
        [116] = "Label",
        [33] = "Menu",
        [34] = "Menu",
        [41] = "Menu",
        [35] = "MenuItem",
        [8] = "MenuItem",
        [45] = "MenuItem",
        [59] = "MenuItem",
        [31] = "List",
        [98] = "List",
        [32] = "ListItem",
        [55] = "Table",
        [66] = "Table",
        [56] = "TableCell",
        [37] = "Tab",
        [38] = "TabPanel",
        [51] = "Slider",
        [11] = "ComboBox",
        [88] = "Link",
        [63] = "ToolBar",
        [54] = "StatusBar",
        [39] = "Panel",
        [20] = "Panel",
        [85] = "Panel",
        [99] = "Panel",
        [49] = "Panel",
        [68] = "Panel",
        [87] = "Panel",
        [27] = "Image",
        [26] = "Image",
        [48] = "ScrollBar",
        [65] = "Tree",
        [91] = "TreeItem",
        [82] = "Document",
        [92] = "Document",
        [93] = "Document",
        [94] = "Document",
        [95] = "Document",
        [96] = "Document",
        [60] = "Terminal",
    };

    /// <inheritdoc />
    public string? Map(uint role)
        => roles.GetValueOrDefault(role);

    /// <inheritdoc />
    public bool IsPassword(uint role)
        => role == 40;

    /// <inheritdoc />
    public bool HasState(IReadOnlyList<uint> states, int state)
        => state >= 0 && state / 32 < states.Count && (states[state / 32] & (1u << (state % 32))) != 0;

    /// <inheritdoc />
    public IReadOnlyList<uint> RolesOf(string member)
        => [.. roles.Where(pair => pair.Value == member).Select(pair => pair.Key)];
}
