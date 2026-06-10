using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Velopack;
using Velopack.Sources;
using WpfApplication = System.Windows.Application;
using WpfMessageBox = System.Windows.MessageBox;

namespace HudWallpaper.App;

internal static class UpdateService
{
    public const string RepositoryUrl = "https://github.com/ZiSangMuZhi/YuWallpaper";

    private static readonly SemaphoreSlim CheckLock = new(1, 1);

    public static async Task CheckForUpdatesAsync(
        SettingsService settings,
        bool userInitiated,
        Window? owner = null,
        CancellationToken cancellationToken = default)
    {
        if (!await CheckLock.WaitAsync(0, cancellationToken))
        {
            if (userInitiated)
            {
                ShowMessage(
                    owner,
                    T(settings, "An update check is already running.", "已经有一个更新检查正在运行。"),
                    T(settings, "Yu Wallpaper Updates", "宇 壁纸更新"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }

            return;
        }

        try
        {
            var manager = new UpdateManager(new GithubSource(RepositoryUrl, accessToken: null, prerelease: false));
            if (!manager.IsInstalled)
            {
                AppLog.Info("Velopack update check skipped because the app is not installed by Velopack.");
                if (userInitiated)
                {
                    ShowMessage(
                        owner,
                        T(
                            settings,
                            "Online updates are available after installing Yu Wallpaper with the Velopack setup package.",
                            "在线更新需要先使用 Velopack 安装包安装宇 壁纸。"),
                        T(settings, "Yu Wallpaper Updates", "宇 壁纸更新"),
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }

                return;
            }

            var pending = manager.UpdatePendingRestart;
            if (pending is not null)
            {
                if (ConfirmRestart(settings, owner, pending.Version.ToString()))
                {
                    manager.ApplyUpdatesAndRestart(pending);
                }

                return;
            }

            var updateInfo = await manager.CheckForUpdatesAsync();
            if (updateInfo is null)
            {
                if (userInitiated)
                {
                    ShowMessage(
                        owner,
                        T(settings, "Yu Wallpaper is up to date.", "宇 壁纸已经是最新版本。"),
                        T(settings, "Yu Wallpaper Updates", "宇 壁纸更新"),
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }

                return;
            }

            var currentVersion = manager.CurrentVersion?.ToString() ?? T(settings, "unknown", "未知");
            var targetVersion = updateInfo.TargetFullRelease.Version.ToString();
            var prompt = T(
                settings,
                $"A new version is available.\n\nCurrent: {currentVersion}\nLatest: {targetVersion}\n\nDownload it and restart Yu Wallpaper now?",
                $"发现新版本。\n\n当前版本：{currentVersion}\n最新版本：{targetVersion}\n\n现在下载并重启宇 壁纸吗？");

            var result = ShowMessage(
                owner,
                prompt,
                T(settings, "Yu Wallpaper Updates", "宇 壁纸更新"),
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (result != MessageBoxResult.Yes)
            {
                return;
            }

            await manager.DownloadUpdatesAsync(updateInfo, progress =>
            {
                if (progress is 0 or 25 or 50 or 75 or 100)
                {
                    AppLog.Info($"Velopack update download progress: {progress}%");
                }
            }, cancellationToken);

            ShowMessage(
                owner,
                T(settings, "The update has been downloaded. Yu Wallpaper will restart now.", "更新已下载，宇 壁纸将立即重启。"),
                T(settings, "Yu Wallpaper Updates", "宇 壁纸更新"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            manager.ApplyUpdatesAndRestart(updateInfo.TargetFullRelease);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            AppLog.Error("Velopack update check failed", ex);
            if (userInitiated)
            {
                ShowMessage(
                    owner,
                    T(settings, $"Update check failed:\n{ex.Message}", $"检查更新失败：\n{ex.Message}"),
                    T(settings, "Yu Wallpaper Updates", "宇 壁纸更新"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }
        finally
        {
            CheckLock.Release();
        }
    }

    private static bool ConfirmRestart(SettingsService settings, Window? owner, string version)
    {
        var result = ShowMessage(
            owner,
            T(
                settings,
                $"Update {version} is already downloaded.\n\nRestart Yu Wallpaper now to apply it?",
                $"更新 {version} 已经下载完成。\n\n现在重启宇 壁纸并应用更新吗？"),
            T(settings, "Yu Wallpaper Updates", "宇 壁纸更新"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        return result == MessageBoxResult.Yes;
    }

    private static MessageBoxResult ShowMessage(
        Window? owner,
        string message,
        string caption,
        MessageBoxButton buttons,
        MessageBoxImage icon)
    {
        var dispatcher = WpfApplication.Current?.Dispatcher;
        if (dispatcher is not null && !dispatcher.CheckAccess())
        {
            return dispatcher.Invoke(() => ShowMessage(owner, message, caption, buttons, icon));
        }

        return owner is null
            ? WpfMessageBox.Show(message, caption, buttons, icon)
            : WpfMessageBox.Show(owner, message, caption, buttons, icon);
    }

    private static string T(SettingsService settings, string english, string chinese)
    {
        return settings.Current.SettingsLanguage == "zh" ? chinese : english;
    }
}
