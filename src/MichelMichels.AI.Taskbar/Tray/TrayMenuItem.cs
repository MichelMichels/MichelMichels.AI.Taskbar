namespace MichelMichels.AI.Taskbar.Tray;

/// <summary>
/// One entry of the tray menu.
/// </summary>
public sealed record TrayMenuItem(string Text, Action? Click = null)
{
    public static TrayMenuItem Separator { get; } = new(string.Empty) { IsSeparator = true };

    public bool IsSeparator { get; private init; }

    /// <summary>
    /// True or false for an on/off item that shows a check mark when on; null for a plain action.
    /// </summary>
    public bool? IsChecked { get; init; }

    public bool IsEnabled { get; init; } = true;

    /// <summary>
    /// Icon as a Segoe Fluent Icons character.
    /// </summary>
    public string? Glyph { get; init; }
}
