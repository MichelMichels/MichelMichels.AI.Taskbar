using MichelMichels.AI.Taskbar.Settings;
using MichelMichels.AI.Taskbar.Tray;
using MichelMichels.AI.Taskbar.Updates;
using Velopack;

namespace MichelMichels.AI.Taskbar;

internal static class Program
{
    private const string SingleInstanceMutexName = @"Local\MichelMichels.AI.Taskbar";

    [STAThread]
    private static void Main()
    {
        // Must run first: the installer starts the app with special arguments during install, update and uninstall.
        VelopackApp.Build()
            .OnBeforeUninstallFastCallback(_ => WindowsStartupRegistration.Unregister())
            .Run();

        using Mutex singleInstanceMutex = new(true, SingleInstanceMutexName, out bool isFirstInstance);
        if (!isFirstInstance)
            return;

        GitHubReleaseUpdater updater = new();
        updater.ApplyPendingUpdate();

        ApplicationConfiguration.Initialize();
        Application.Run(new TaskbarApplicationContext(updater));
    }
}
