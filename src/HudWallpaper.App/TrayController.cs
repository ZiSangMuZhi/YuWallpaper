using System;
using System.IO;
using Forms = System.Windows.Forms;
using WpfApplication = System.Windows.Application;

namespace HudWallpaper.App;

internal sealed class TrayController : IDisposable
{
    private readonly WpfApplication _app;
    private readonly WallpaperWindow _wallpaperWindow;
    private readonly SettingsService _settings;
    private readonly Forms.NotifyIcon _notifyIcon;
    private SettingsWindow? _settingsWindow;

    public TrayController(WpfApplication app, WallpaperWindow wallpaperWindow, SettingsService settings)
    {
        _app = app;
        _wallpaperWindow = wallpaperWindow;
        _settings = settings;
        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");

        _notifyIcon = new Forms.NotifyIcon
        {
            Icon = new System.Drawing.Icon(iconPath),
            Text = "Yu Wallpaper",
            Visible = true,
            ContextMenuStrip = BuildMenu()
        };
        _notifyIcon.DoubleClick += (_, _) => ShowSettings();
    }

    private Forms.ContextMenuStrip BuildMenu()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Settings", null, (_, _) => ShowSettings());
        menu.Items.Add("Reload Yu Wallpaper", null, (_, _) => _wallpaperWindow.ReloadWallpaper());
        menu.Items.Add("Check for updates", null, async (_, _) => await UpdateService.CheckForUpdatesAsync(_settings, userInitiated: true));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => Exit());
        return menu;
    }

    private void ShowSettings()
    {
        if (_settingsWindow is { IsVisible: true })
        {
            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new SettingsWindow(_settings);
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    private void Exit()
    {
        _notifyIcon.Visible = false;
        _app.Dispatcher.BeginInvoke(() =>
        {
            _settingsWindow?.Close();
            _wallpaperWindow.Close();
            _app.Shutdown();
        });
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }
}
