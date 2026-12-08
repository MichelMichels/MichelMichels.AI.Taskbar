using MichelMichels.AI.Taskbar.Interop;

namespace MichelMichels.AI.Taskbar.Transparency;

/// <summary>
/// Finds the taskbar windows: the primary one and one per extra monitor.
/// </summary>
public static class TaskbarWindows
{
    private const string PrimaryClassName = "Shell_TrayWnd";
    private const string SecondaryClassName = "Shell_SecondaryTrayWnd";

    public static List<nint> FindAll()
    {
        List<nint> windows = [];

        nint primary = NativeMethods.FindWindow(PrimaryClassName, null);
        if (primary != 0)
            windows.Add(primary);

        NativeMethods.EnumWindows((window, _) =>
        {
            if (GetClassName(window) == SecondaryClassName)
                windows.Add(window);

            return true;
        }, 0);

        return windows;
    }

    /// <summary>
    /// The id of the explorer process that owns the taskbar, or 0 when there is no taskbar.
    /// </summary>
    public static uint GetExplorerProcessId()
    {
        nint primary = NativeMethods.FindWindow(PrimaryClassName, null);
        if (primary == 0)
            return 0;

        NativeMethods.GetWindowThreadProcessId(primary, out uint processId);
        return processId;
    }

    private static string GetClassName(nint window)
    {
        char[] buffer = new char[256];
        int length = NativeMethods.GetClassName(window, buffer, buffer.Length);
        return new string(buffer, 0, length);
    }
}
