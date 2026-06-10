using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using Velopack;

namespace HudWallpaper.App;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        VelopackApp.Build().Run();

        var settings = new SettingsService();
        settings.Load();
        _ = ApplyProcessPriority(settings.Current.HighPriority);
        _ = StartupManager.SetEnabled(settings.Current.StartWithWindows);

        var app = new System.Windows.Application
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown
        };

        var window = new WallpaperWindow(settings);
        using var tray = new TrayController(app, window, settings);
        app.MainWindow = window;
        window.Show();
        StartStartupUpdateCheck(app, settings);
        app.Run();
    }

    private static void StartStartupUpdateCheck(System.Windows.Application app, SettingsService settings)
    {
        if (!settings.Current.CheckForUpdatesOnStartup)
        {
            return;
        }

        _ = app.Dispatcher.InvokeAsync(async () =>
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(8));
                await UpdateService.CheckForUpdatesAsync(settings, userInitiated: false);
            }
            catch (Exception ex)
            {
                AppLog.Error("Startup update check failed", ex);
            }
        });
    }

    internal static bool ApplyProcessPriority(bool highPriority)
    {
        try
        {
            var process = Process.GetCurrentProcess();
            var expected = highPriority
                ? ProcessPriorityClass.High
                : ProcessPriorityClass.Normal;
            process.PriorityClass = expected;
            process.Refresh();
            return process.PriorityClass == expected;
        }
        catch (Exception ex)
        {
            // Priority changes can fail under restricted policies; keep the app running.
            AppLog.Error("Priority setting failed", ex);
            return false;
        }
    }
}
