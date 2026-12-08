namespace MichelMichels.AI.Taskbar.Tray;

/// <summary>
/// The menu that opens when the user right-clicks the tray icon.
/// </summary>
public interface ITrayMenu : IDisposable
{
    void Show(IReadOnlyList<TrayMenuItem> items);
}
