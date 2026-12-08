using Microsoft.Win32;

namespace MichelMichels.AI.Taskbar.Settings;

/// <summary>
/// Starts the app when the user signs in to Windows, through the per-user Run key (no admin rights needed).
/// </summary>
public static class WindowsStartupRegistration
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "MichelMichels.AI.Taskbar";

    public static bool IsRegistered()
    {
        using RegistryKey? runKey = Registry.CurrentUser.OpenSubKey(RunKeyPath);
        return runKey?.GetValue(ValueName) is string command
            && string.Equals(command, GetCommand(), StringComparison.OrdinalIgnoreCase);
    }

    public static void Register()
    {
        using RegistryKey runKey = Registry.CurrentUser.CreateSubKey(RunKeyPath);
        runKey.SetValue(ValueName, GetCommand());
    }

    public static void Unregister()
    {
        using RegistryKey? runKey = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
        runKey?.DeleteValue(ValueName, throwOnMissingValue: false);
    }

    private static string GetCommand()
    {
        string executablePath = Environment.ProcessPath ?? Application.ExecutablePath;
        return $"\"{executablePath}\"";
    }
}
