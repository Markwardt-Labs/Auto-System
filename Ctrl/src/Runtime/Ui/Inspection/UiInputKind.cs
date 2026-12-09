namespace Markwardt.ControlScript;

/// <summary>
/// What an input action does to a window, as a user would.
/// </summary>
internal enum UiInputKind
{
    /// <summary>Click at the center of a node.</summary>
    Click,
    /// <summary>Double click at the center of a node.</summary>
    DoubleClick,
    /// <summary>Right click at the center of a node.</summary>
    RightClick,
    /// <summary>Move the pointer to the center of a node.</summary>
    Hover,
    /// <summary>Focus a node and type text.</summary>
    Type,
    /// <summary>Press a key.</summary>
    Key,
    /// <summary>Scroll the wheel over a node.</summary>
    Scroll,
    /// <summary>Move keyboard focus to a node.</summary>
    Focus,
    /// <summary>Choose an item of a dropdown, a row of a list or table, or a tab.</summary>
    Select,
    /// <summary>Set the value of a slider, check box, switch, date picker or input as the user would, firing its change event.</summary>
    SetValue,
}
