using Microsoft.Win32;

namespace MichelMichels.AI.Taskbar.Tray;

/// <summary>
/// Reads the light or dark mode of the taskbar. The taskbar follows the Windows mode, not the app mode.
/// </summary>
public static class WindowsTheme
{
    private const string PersonalizeKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string SystemUsesLightThemeValueName = "SystemUsesLightTheme";

    public static bool IsTaskbarLight()
    {
        using RegistryKey? personalizeKey = Registry.CurrentUser.OpenSubKey(PersonalizeKeyPath);
        return personalizeKey?.GetValue(SystemUsesLightThemeValueName) is not int value || value != 0;
    }
}
