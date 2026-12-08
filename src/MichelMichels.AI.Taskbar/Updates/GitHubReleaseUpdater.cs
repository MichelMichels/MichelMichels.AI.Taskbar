using Velopack;
using Velopack.Sources;

namespace MichelMichels.AI.Taskbar.Updates;

/// <summary>
/// Updates the installed app from the releases of the GitHub repository. Does nothing when the app is not
/// installed (f.e. when it runs from the build output).
/// </summary>
public sealed class GitHubReleaseUpdater
{
    private const string RepositoryUrl = "https://github.com/MichelMichels/MichelMichels.AI.Taskbar";

    private readonly UpdateManager updateManager = new(new GithubSource(RepositoryUrl, null, false));
    private UpdateInfo? downloadedUpdate;

    public bool IsInstalled => updateManager.IsInstalled;

    public string? CurrentVersion => updateManager.CurrentVersion?.ToString();

    public string? DownloadedVersion => downloadedUpdate?.TargetFullRelease.Version.ToString();

    public async Task<string?> DownloadLatestRelease(CancellationToken cancellationToken)
    {
        if (!IsInstalled)
            return null;

        UpdateInfo? update = await updateManager.CheckForUpdatesAsync();
        if (update is null)
            return null;

        await updateManager.DownloadUpdatesAsync(update, null, cancellationToken);
        downloadedUpdate = update;
        return DownloadedVersion;
    }

    public void RestartAndApplyUpdate()
    {
        if (downloadedUpdate is not null)
            updateManager.ApplyUpdatesAndRestart(downloadedUpdate.TargetFullRelease);
    }

    public void ApplyUpdateAfterExit()
    {
        if (downloadedUpdate is not null)
            updateManager.WaitExitThenApplyUpdates(downloadedUpdate.TargetFullRelease, silent: true, restart: false);
    }

    public void ApplyPendingUpdate()
    {
        if (IsInstalled && updateManager.UpdatePendingRestart is VelopackAsset pendingUpdate)
            updateManager.ApplyUpdatesAndRestart(pendingUpdate);
    }
}
