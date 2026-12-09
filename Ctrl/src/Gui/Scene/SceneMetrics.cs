namespace Markwardt.ControlScript;

/// <summary>
/// The fixed dimensions of widget chrome and the intrinsic sizes of leaf widgets, in logical pixels.
/// </summary>
internal sealed record SceneMetrics
{
    /// <summary>
    /// Gets the thickness of a splitter divider.
    /// </summary>
    public double SplitterThickness { get; init; } = 6;

    /// <summary>
    /// Gets the thickness of a scroll bar.
    /// </summary>
    public double ScrollbarThickness { get; init; } = 8;

    /// <summary>
    /// Gets the shortest length of a scroll bar thumb.
    /// </summary>
    public double ScrollbarMinimumThumb { get; init; } = 24;

    /// <summary>
    /// Gets the size of a check box square.
    /// </summary>
    public double CheckBoxSize { get; init; } = 18;

    /// <summary>
    /// Gets the space between a check box or switch and its label.
    /// </summary>
    public double ControlSpacing { get; init; } = 8;

    /// <summary>
    /// Gets the width of a switch track.
    /// </summary>
    public double SwitchWidth { get; init; } = 36;

    /// <summary>
    /// Gets the height of a switch track.
    /// </summary>
    public double SwitchHeight { get; init; } = 20;

    /// <summary>
    /// Gets the content height of a slider.
    /// </summary>
    public double SliderHeight { get; init; } = 20;

    /// <summary>
    /// Gets the content width of a slider.
    /// </summary>
    public double SliderWidth { get; init; } = 160;

    /// <summary>
    /// Gets the thickness of a slider track.
    /// </summary>
    public double SliderTrackHeight { get; init; } = 4;

    /// <summary>
    /// Gets the diameter of a slider thumb.
    /// </summary>
    public double SliderThumbSize { get; init; } = 16;

    /// <summary>
    /// Gets the content width of an input.
    /// </summary>
    public double InputWidth { get; init; } = 160;

    /// <summary>
    /// Gets the content width of a text area.
    /// </summary>
    public double TextAreaWidth { get; init; } = 240;

    /// <summary>
    /// Gets the default number of rows of a text area.
    /// </summary>
    public int TextAreaRows { get; init; } = 3;

    /// <summary>
    /// Gets the width reserved for the arrow of a dropdown.
    /// </summary>
    public double DropdownArrowWidth { get; init; } = 24;

    /// <summary>
    /// Gets the content width of a date picker.
    /// </summary>
    public double DatePickerWidth { get; init; } = 120;

    /// <summary>
    /// Gets the length of a progress bar.
    /// </summary>
    public double ProgressBarWidth { get; init; } = 160;

    /// <summary>
    /// Gets the thickness of a progress bar.
    /// </summary>
    public double ProgressBarHeight { get; init; } = 8;

    /// <summary>
    /// Gets the size of a spinner.
    /// </summary>
    public double SpinnerSize { get; init; } = 24;

    /// <summary>
    /// Gets the default width of a canvas.
    /// </summary>
    public double CanvasWidth { get; init; } = 300;

    /// <summary>
    /// Gets the default height of a canvas.
    /// </summary>
    public double CanvasHeight { get; init; } = 150;

    /// <summary>
    /// Gets the size of an image that cannot be read, drawn as a placeholder.
    /// </summary>
    public double ImagePlaceholderSize { get; init; } = 48;

    /// <summary>
    /// Gets the default width of a list or table.
    /// </summary>
    public double CollectionWidth { get; init; } = 240;

    /// <summary>
    /// Gets the tallest automatic height of a list or table.
    /// </summary>
    public double CollectionMaximumAutoHeight { get; init; } = 240;

    /// <summary>
    /// Gets the vertical padding inside a tab header.
    /// </summary>
    public double TabHeaderPaddingVertical { get; init; } = 8;

    /// <summary>
    /// Gets the horizontal padding inside a tab header.
    /// </summary>
    public double TabHeaderPaddingHorizontal { get; init; } = 14;

    /// <summary>
    /// Gets the height of a table header.
    /// </summary>
    public double TableHeaderHeight { get; init; } = 30;

    /// <summary>
    /// Gets the horizontal padding inside a table header cell.
    /// </summary>
    public double TableHeaderPaddingHorizontal { get; init; } = 8;

    /// <summary>
    /// Gets the vertical padding of a menu bar entry.
    /// </summary>
    public double MenuPaddingVertical { get; init; } = 6;

    /// <summary>
    /// Gets the horizontal padding of a menu bar entry or menu item.
    /// </summary>
    public double MenuPaddingHorizontal { get; init; } = 12;

    /// <summary>
    /// Gets the height of a menu separator row.
    /// </summary>
    public double SeparatorHeight { get; init; } = 9;

    /// <summary>
    /// Gets the narrowest width of a menu popup.
    /// </summary>
    public double MenuPopupMinimumWidth { get; init; } = 160;

    /// <summary>
    /// Gets the thickness of a divider line.
    /// </summary>
    public double DividerThickness { get; init; } = 1;

    /// <summary>
    /// Gets the default row height of a table.
    /// </summary>
    public double TableRowHeight { get; init; } = 28;

    /// <summary>
    /// Gets the default width of a window button in a title bar.
    /// </summary>
    public double TitleBarButtonWidth { get; init; } = 40;
}
