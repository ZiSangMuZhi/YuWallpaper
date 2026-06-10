using System.Diagnostics;
using Microsoft.Win32;

namespace HudWallpaper.Uninstaller;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new UninstallerForm());
    }
}

internal sealed class UninstallerForm : Form
{
    private const string DisplayName = "Yu Wallpaper";
    private const string StartupValueName = "YuWallpaper";
    private const string LegacyStartupValueName = "HudWallpaper";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupTaskName = "Yu Wallpaper";
    private const string StartupShortcutName = "Yu Wallpaper.lnk";

    private readonly CheckBox _removeUserSettings = new();
    private readonly Label _status = new();
    private readonly Button _uninstallButton = new();
    private readonly Button _cancelButton = new();
    private readonly string _installDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);

    public UninstallerForm()
    {
        Text = "Yu Wallpaper 卸载程序";
        ClientSize = new Size(560, 280);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(22, 23, 21);
        ForeColor = Color.FromArgb(238, 228, 214);
        Font = new Font("Segoe UI", 9F);

        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
        if (File.Exists(iconPath))
        {
            Icon = new Icon(iconPath);
        }
        else if (Environment.ProcessPath is { } processPath && File.Exists(processPath))
        {
            Icon = Icon.ExtractAssociatedIcon(processPath);
        }

        BuildUi();
    }

    private void BuildUi()
    {
        Controls.Add(new Label
        {
            Text = "YU WALLPAPER",
            AutoSize = false,
            Location = new Point(28, 24),
            Size = new Size(380, 34),
            Font = new Font("Segoe UI Semibold", 18F),
            ForeColor = Color.FromArgb(245, 238, 228, 214)
        });

        Controls.Add(new Label
        {
            Text = "卸载桌面 HUD 动态壁纸应用。",
            AutoSize = false,
            Location = new Point(30, 62),
            Size = new Size(480, 24),
            ForeColor = Color.FromArgb(170, 172, 160)
        });

        Controls.Add(new Label
        {
            Text = $"安装位置：{_installDir}",
            AutoSize = false,
            Location = new Point(30, 106),
            Size = new Size(500, 42),
            ForeColor = Color.FromArgb(238, 228, 214)
        });

        _removeUserSettings.Text = "同时删除用户设置和 WebView 数据";
        _removeUserSettings.AutoSize = true;
        _removeUserSettings.Location = new Point(30, 162);
        _removeUserSettings.Checked = false;
        Controls.Add(_removeUserSettings);

        _status.Text = "准备卸载。";
        _status.AutoSize = false;
        _status.Location = new Point(30, 196);
        _status.Size = new Size(500, 26);
        _status.ForeColor = Color.FromArgb(170, 172, 160);
        Controls.Add(_status);

        _uninstallButton.Text = "卸载";
        _uninstallButton.Location = new Point(352, 232);
        _uninstallButton.Size = new Size(82, 32);
        _uninstallButton.Click += (_, _) => Uninstall();
        Controls.Add(_uninstallButton);

        _cancelButton.Text = "取消";
        _cancelButton.Location = new Point(448, 232);
        _cancelButton.Size = new Size(82, 32);
        _cancelButton.Click += (_, _) => Close();
        Controls.Add(_cancelButton);
    }

    private void Uninstall()
    {
        var confirm = MessageBox.Show(
            this,
            $"确定要卸载 {DisplayName} 吗？",
            Text,
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes)
        {
            return;
        }

        SetBusy(true);
        try
        {
            _status.Text = "正在停止应用。";
            StopInstalledApp();

            _status.Text = "正在移除开机自启。";
            RemoveStartupEntries();

            _status.Text = "正在删除开始菜单快捷方式。";
            RemoveStartMenuShortcuts();

            if (_removeUserSettings.Checked)
            {
                _status.Text = "正在删除用户设置。";
                RemoveUserSettings();
            }

            _status.Text = "正在删除安装目录。";
            ScheduleInstallDirectoryRemoval();
            MessageBox.Show(this, "卸载已开始，安装目录会在窗口关闭后删除。", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            Close();
        }
        catch (Exception ex)
        {
            _status.Text = "卸载失败。";
            MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            SetBusy(false);
        }
    }

    private void SetBusy(bool busy)
    {
        _uninstallButton.Enabled = !busy;
        _cancelButton.Enabled = !busy;
        _removeUserSettings.Enabled = !busy;
    }

    private void StopInstalledApp()
    {
        var currentProcessId = Environment.ProcessId;
        foreach (var process in Process.GetProcessesByName("YuWallpaper").Concat(Process.GetProcessesByName("HudWallpaper")))
        {
            try
            {
                if (process.Id == currentProcessId)
                {
                    continue;
                }

                var path = process.MainModule?.FileName;
                if (path is not null && path.StartsWith(_installDir, StringComparison.OrdinalIgnoreCase))
                {
                    process.Kill();
                    process.WaitForExit(3000);
                }
            }
            catch
            {
                // The directory removal step will surface locked files if a process cannot be stopped.
            }
        }
    }

    private static void RemoveStartupEntries()
    {
        DeleteScheduledTask();
        DeleteStartupShortcut();
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, true);
        key?.DeleteValue(StartupValueName, false);
        key?.DeleteValue(LegacyStartupValueName, false);
    }

    private static void DeleteScheduledTask()
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = "schtasks.exe",
                Arguments = $"/Delete /TN \"{StartupTaskName}\" /F",
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                UseShellExecute = false
            });
            process?.WaitForExit(5000);
        }
        catch
        {
            // Registry cleanup still runs even if the scheduled task is already gone.
        }
    }

    private static void DeleteStartupShortcut()
    {
        try
        {
            var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), StartupShortcutName);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Startup cleanup should not block uninstalling the files.
        }
    }

    private static void RemoveStartMenuShortcuts()
    {
        var programs = Environment.GetFolderPath(Environment.SpecialFolder.StartMenu);
        var shortcutDir = Path.Combine(programs, "Programs", DisplayName);
        if (Directory.Exists(shortcutDir))
        {
            Directory.Delete(shortcutDir, true);
        }

        var legacyShortcutDir = Path.Combine(programs, "Programs", "HudWallpaper");
        if (Directory.Exists(legacyShortcutDir))
        {
            Directory.Delete(legacyShortcutDir, true);
        }
    }

    private static void RemoveUserSettings()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        foreach (var path in new[]
                 {
                     Path.Combine(localAppData, "YuWallpaper"),
                     Path.Combine(localAppData, "HudWallpaper")
                 })
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, true);
            }
        }
    }

    private void ScheduleInstallDirectoryRemoval()
    {
        var command = $"/c timeout /t 1 /nobreak > nul & rmdir /s /q \"{_installDir}\"";
        Process.Start(new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = command,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            UseShellExecute = false
        });
    }
}
