using MichelMichels.AI.Taskbar.Interop;

namespace MichelMichels.AI.Taskbar.Transparency;

/// <summary>
/// Loads the native tap DLL into explorer.exe through XAML diagnostics, then tells it to make the
/// taskbar background transparent or to restore it. The DLL is the C++ project MichelMichels.AI.Taskbar.Tap.
/// </summary>
public sealed class TaskbarTapInjector
{
    // Must match TapClassId in TaskbarTap.cpp.
    private static readonly Guid TapClassId = new("CA046B73-DC2A-4C0C-91E3-2D8C742B4162");

    private const string ControlWindowClassName = "MichelMichels.AI.Taskbar.Tap";
    private const uint WmSetBackground = 0x8001; // WM_APP + 1, matches the DLL.
    private static readonly nint HwndMessage = -3;

    private readonly string tapDllPath;
    private uint injectedExplorerProcessId;

    public TaskbarTapInjector(string tapDllPath)
    {
        this.tapDllPath = tapDllPath ?? throw new ArgumentNullException(nameof(tapDllPath));
    }

    /// <summary>
    /// Loads the DLL into the explorer process once. Returns the HRESULT of the attach, or 0 when it is
    /// already loaded. XAML diagnostics only attaches once per explorer session, so a later explorer restart
    /// needs a fresh call, which this handles by tracking the process id.
    /// </summary>
    public int EnsureInjected(uint explorerProcessId)
    {
        if (injectedExplorerProcessId == explorerProcessId)
            return 0;

        string endPoint = "MichelMichels.AI.Taskbar." + Guid.NewGuid().ToString("N");
        int result = NativeMethods.InitializeXamlDiagnosticsEx(endPoint, explorerProcessId, null, tapDllPath, TapClassId, null);
        if (result >= 0)
            injectedExplorerProcessId = explorerProcessId;

        return result;
    }

    /// <summary>
    /// Tells every loaded tap to make the taskbar background transparent or to restore it.
    /// </summary>
    /// <returns>The number of taps that answered.</returns>
    public int SetBackgroundTransparent(bool transparent)
    {
        int answered = 0;
        nint control = 0;
        while ((control = NativeMethods.FindWindowEx(HwndMessage, control, ControlWindowClassName, null)) != 0)
        {
            nint wParam = transparent ? 1 : 0;
            if (NativeMethods.SendMessageTimeout(control, WmSetBackground, wParam, 0, NativeMethods.SMTO_ABORTIFHUNG, 2000, out _) != 0)
                answered++;
        }

        return answered;
    }

    public void Reset()
    {
        injectedExplorerProcessId = 0;
    }
}
