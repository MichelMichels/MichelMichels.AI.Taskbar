using System.ComponentModel;
using System.IO;
using MichelMichels.AI.Taskbar.Settings;
using MichelMichels.AI.Taskbar.Transparency;
using MichelMichels.AI.Taskbar.Updates;

namespace MichelMichels.AI.Taskbar.Tray;

/// <summary>
/// Runs the app without a window: a tray icon to control it. The first feature is the experimental
/// translucent taskbar.
/// </summary>
public sealed class TaskbarApplicationContext : ApplicationContext
{
    private const string AppName = "Taskbar";
    private const int BalloonTimeout = 5000;

    private static readonly TimeSpan FirstUpdateCheckDelay = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan UpdateCheckInterval = TimeSpan.FromHours(6);

    private readonly GitHubReleaseUpdater updater;
    private readonly TaskbarSettingsStore settingsStore = new();
    private readonly TaskbarSettings settings;
    private readonly TaskbarTransparencyController transparency = new();
    private readonly TaskbarCreatedListener taskbarCreatedListener = new();
    private readonly NotifyIcon notifyIcon = new();
    private readonly ITrayMenu trayMenu = new FluentTrayMenu();
    private readonly System.Windows.Forms.Timer updateTimer = new();
    private readonly CancellationTokenSource shutdownTokenSource = new();
    private Icon? currentIcon;
    private bool isCheckingForUpdates;

    public TaskbarApplicationContext(GitHubReleaseUpdater updater)
    {
        this.updater = updater ?? throw new ArgumentNullException(nameof(updater));
        settings = settingsStore.Load();

        notifyIcon.MouseClick += OnNotifyIconClicked;
        taskbarCreatedListener.TaskbarCreated += OnTaskbarCreated;

        if (updater.IsInstalled)
        {
            updateTimer.Interval = (int)FirstUpdateCheckDelay.TotalMilliseconds;
            updateTimer.Tick += OnUpdateTimerTick;
            updateTimer.Start();
        }

        UpdateIcon();
        notifyIcon.Visible = true;

        if (settings.TranslucentTaskbar && transparency.IsSupported)
            _ = ApplyTransparency(settings.TranslucentTaskbar, report: false);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            shutdownTokenSource.Cancel();

            // Leave the taskbar as we found it.
            if (settings.TranslucentTaskbar && transparency.IsSupported)
                _ = transparency.Apply(false, CancellationToken.None);

            shutdownTokenSource.Dispose();
            updateTimer.Dispose();
            taskbarCreatedListener.Dispose();
            notifyIcon.Visible = false;
            notifyIcon.Dispose();
            trayMenu.Dispose();
            currentIcon?.Dispose();
        }

        base.Dispose(disposing);
    }

    private void UpdateIcon()
    {
        Icon? previousIcon = currentIcon;
        currentIcon = TrayIconRenderer.Create(settings.TranslucentTaskbar, SystemInformation.SmallIconSize);
        notifyIcon.Icon = currentIcon;
        previousIcon?.Dispose();

        string name = updater.CurrentVersion is string version ? $"{AppName} {version}" : AppName;
        notifyIcon.Text = settings.TranslucentTaskbar ? $"{name}: translucent taskbar on" : name;
    }

    private void SaveSettings()
    {
        try
        {
            settingsStore.Save(settings);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            notifyIcon.ShowBalloonTip(BalloonTimeout, AppName, $"Could not save the settings: {exception.Message}", ToolTipIcon.Warning);
        }
    }

    private void OnNotifyIconClicked(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right)
            trayMenu.Show(CreateMenuItems());
    }

    private List<TrayMenuItem> CreateMenuItems()
    {
        // Built on every open, so the check marks always show the current state.
        List<TrayMenuItem> items =
        [
            new TrayMenuItem("Translucent taskbar (experimental)", ToggleTransparency)
            {
                Glyph = "",
                IsChecked = settings.TranslucentTaskbar,
                IsEnabled = transparency.IsSupported,
            },
            TrayMenuItem.Separator,
            new TrayMenuItem("Start with Windows", ToggleStartWithWindows) { IsChecked = WindowsStartupRegistration.IsRegistered() },
            TrayMenuItem.Separator,
        ];

        if (updater.DownloadedVersion is string downloadedVersion)
            items.Add(new TrayMenuItem($"Restart to update to {downloadedVersion}", updater.RestartAndApplyUpdate) { Glyph = "" });
        else if (updater.IsInstalled)
            items.Add(new TrayMenuItem("Check for updates", () => _ = CheckForUpdates(isRequestedByUser: true)) { Glyph = "", IsEnabled = !isCheckingForUpdates });

        items.Add(new TrayMenuItem("Exit", Exit) { Glyph = "" });
        return items;
    }

    private void ToggleTransparency()
    {
        settings.TranslucentTaskbar = !settings.TranslucentTaskbar;
        UpdateIcon();
        SaveSettings();
        _ = ApplyTransparency(settings.TranslucentTaskbar, report: true);
    }

    private async Task ApplyTransparency(bool enabled, bool report)
    {
        try
        {
            TransparencyResult result = await transparency.Apply(enabled, shutdownTokenSource.Token);
            if (report && enabled && !result.HadVisibleTarget)
            {
                // Honest about the experiment: on this Windows build the taskbar background may be out of reach.
                notifyIcon.ShowBalloonTip(BalloonTimeout, AppName,
                    "Translucent taskbar is on, but this Windows build may not show a visible change.", ToolTipIcon.Info);
            }
        }
        catch (OperationCanceledException)
        {
            // The app is exiting.
        }
        catch (Exception exception) when (report)
        {
            notifyIcon.ShowBalloonTip(BalloonTimeout, AppName, $"Could not change the taskbar: {exception.Message}", ToolTipIcon.Warning);
        }
    }

    private void OnTaskbarCreated(object? sender, EventArgs e)
    {
        // Explorer restarted: the tap is gone and the taskbar is new, so apply again from scratch.
        transparency.OnTaskbarRecreated();
        if (settings.TranslucentTaskbar && transparency.IsSupported)
            _ = ApplyTransparency(true, report: false);
    }

    private void OnUpdateTimerTick(object? sender, EventArgs e)
    {
        updateTimer.Interval = (int)UpdateCheckInterval.TotalMilliseconds;
        _ = CheckForUpdates(isRequestedByUser: false);
    }

    private async Task CheckForUpdates(bool isRequestedByUser)
    {
        if (isCheckingForUpdates || updater.DownloadedVersion is not null)
            return;

        isCheckingForUpdates = true;
        try
        {
            string? version = await updater.DownloadLatestRelease(shutdownTokenSource.Token);
            if (version is not null)
            {
                updateTimer.Stop();
                notifyIcon.ShowBalloonTip(BalloonTimeout, AppName, $"Version {version} is ready. It installs when {AppName} restarts, or right away from the tray menu.", ToolTipIcon.Info);
            }
            else if (isRequestedByUser)
            {
                notifyIcon.ShowBalloonTip(BalloonTimeout, AppName, "You have the latest version.", ToolTipIcon.Info);
            }
        }
        catch (OperationCanceledException)
        {
            // The app is exiting.
        }
        catch (Exception exception) when (isRequestedByUser)
        {
            notifyIcon.ShowBalloonTip(BalloonTimeout, AppName, $"Could not check for updates: {exception.Message}", ToolTipIcon.Warning);
        }
        catch (Exception)
        {
            // A background check failed (f.e. no internet connection): the next check tries again.
        }
        finally
        {
            isCheckingForUpdates = false;
        }
    }

    private void ToggleStartWithWindows()
    {
        if (WindowsStartupRegistration.IsRegistered())
            WindowsStartupRegistration.Unregister();
        else
            WindowsStartupRegistration.Register();
    }

    private void Exit()
    {
        updater.ApplyUpdateAfterExit();
        ExitThread();
    }
}
