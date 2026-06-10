using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace HudWallpaper.Installer;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new InstallerForm());
    }
}

internal sealed class InstallerForm : Form
{
    private const string AppName = "YuWallpaper";
    private const string DisplayName = "Yu Wallpaper";
    private const string ExeName = "YuWallpaper.exe";
    private const string UninstallExeName = "uninstall.exe";
    private const string StartupValueName = "YuWallpaper";
    private const string LegacyStartupValueName = "HudWallpaper";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupTaskName = "Yu Wallpaper";
    private const string StartupShortcutName = "Yu Wallpaper.lnk";

    private readonly TextBox _installPath = new();
    private readonly CheckBox _startWithWindows = new();
    private readonly CheckBox _launchAfterInstall = new();
    private readonly ProgressBar _progress = new();
    private readonly Label _status = new();
    private readonly Button _installButton = new();
    private readonly Button _cancelButton = new();
    private readonly Button _browseButton = new();
    private readonly Button _termsButton = new();
    private readonly CheckBox _acceptTerms = new();

    public InstallerForm()
    {
        Text = "Yu Wallpaper 安装程序";
        ClientSize = new Size(620, 446);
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
        var title = new Label
        {
            Text = "YU WALLPAPER",
            AutoSize = false,
            Location = new Point(28, 26),
            Size = new Size(380, 34),
            Font = new Font("Segoe UI Semibold", 18F),
            ForeColor = Color.FromArgb(245, 238, 228, 214)
        };

        var subtitle = new Label
        {
            Text = "安装桌面 HUD 动态壁纸应用。",
            AutoSize = false,
            Location = new Point(30, 62),
            Size = new Size(500, 24),
            ForeColor = Color.FromArgb(170, 172, 160)
        };

        var pathLabel = new Label
        {
            Text = "安装位置",
            AutoSize = true,
            Location = new Point(30, 118),
            ForeColor = Color.FromArgb(238, 228, 214)
        };

        _installPath.Location = new Point(30, 144);
        _installPath.Size = new Size(448, 27);
        _installPath.Text = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs",
            AppName);

        _browseButton.Text = "浏览";
        _browseButton.Location = new Point(492, 143);
        _browseButton.Size = new Size(96, 30);
        _browseButton.Click += (_, _) => BrowseInstallPath();

        _startWithWindows.Text = "随 Windows 开机自启";
        _startWithWindows.Checked = true;
        _startWithWindows.AutoSize = true;
        _startWithWindows.Location = new Point(30, 202);

        _launchAfterInstall.Text = "安装完成后启动 Yu Wallpaper";
        _launchAfterInstall.Checked = true;
        _launchAfterInstall.AutoSize = true;
        _launchAfterInstall.Location = new Point(30, 232);

        _acceptTerms.Text = "我已阅读并同意使用条款（禁止用于商业盈利）";
        _acceptTerms.AutoSize = true;
        _acceptTerms.Location = new Point(30, 266);
        _acceptTerms.CheckedChanged += (_, _) => UpdateInstallButtonState();

        _termsButton.Text = "查看使用条款";
        _termsButton.Location = new Point(492, 260);
        _termsButton.Size = new Size(96, 30);
        _termsButton.Click += (_, _) => ShowTerms();

        _progress.Location = new Point(30, 329);
        _progress.Size = new Size(558, 12);
        _progress.Style = ProgressBarStyle.Continuous;

        _status.Text = "准备安装。";
        _status.AutoSize = false;
        _status.Location = new Point(30, 351);
        _status.Size = new Size(558, 26);
        _status.ForeColor = Color.FromArgb(170, 172, 160);

        _installButton.Text = "安装";
        _installButton.Location = new Point(390, 398);
        _installButton.Size = new Size(94, 32);
        _installButton.Click += async (_, _) => await InstallAsync();
        _installButton.Enabled = false;

        _cancelButton.Text = "取消";
        _cancelButton.Location = new Point(494, 398);
        _cancelButton.Size = new Size(94, 32);
        _cancelButton.Click += (_, _) => Close();

        Controls.AddRange([
            title,
            subtitle,
            pathLabel,
            _installPath,
            _browseButton,
            _startWithWindows,
            _launchAfterInstall,
            _acceptTerms,
            _termsButton,
            _progress,
            _status,
            _installButton,
            _cancelButton
        ]);
    }

    private void BrowseInstallPath()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "选择 Yu Wallpaper 的安装位置。",
            SelectedPath = _installPath.Text
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _installPath.Text = dialog.SelectedPath;
        }
    }

    private void ShowTerms()
    {
        using var dialog = new TermsForm(ReadTermsText());
        dialog.ShowDialog(this);
    }

    private static string ReadTermsText()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("TermsOfUse.md");
        if (stream is null)
        {
            return "Terms of Use resource is missing. Please rebuild the installer.";
        }

        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }

    private void UpdateInstallButtonState()
    {
        _installButton.Enabled = _acceptTerms.Checked && _installPath.Enabled;
    }

    private async Task InstallAsync()
    {
        if (!_acceptTerms.Checked)
        {
            MessageBox.Show(this, "请先阅读并同意使用条款。", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var targetDir = _installPath.Text.Trim();
        if (string.IsNullOrWhiteSpace(targetDir))
        {
            MessageBox.Show(this, "请选择安装位置。", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        SetBusy(true);
        var startWithWindows = _startWithWindows.Checked;
        var launchAfterInstall = _launchAfterInstall.Checked;
        try
        {
            await Task.Run(() => Install(targetDir, startWithWindows, launchAfterInstall));
            _progress.Value = 100;
            _status.Text = "安装完成。";
            MessageBox.Show(this, "Yu Wallpaper 已安装完成。", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            Close();
        }
        catch (Exception ex)
        {
            _status.Text = "安装失败。";
            MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void Install(string targetDir, bool startWithWindows, bool launchAfterInstall)
    {
        var resources = Assembly.GetExecutingAssembly()
            .GetManifestResourceNames()
            .Where(name => name.StartsWith("Payload", StringComparison.OrdinalIgnoreCase))
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (resources.Length == 0)
        {
            throw new InvalidOperationException("The installer does not contain a payload. Rebuild it with dist\\payload present.");
        }

        Directory.CreateDirectory(targetDir);
        StopInstalledApp(targetDir);

        for (var i = 0; i < resources.Length; i++)
        {
            var resourceName = resources[i];
            var relativePath = GetPayloadRelativePath(resourceName);
            var destination = Path.Combine(targetDir, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);

            using var input = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName) ??
                              throw new InvalidOperationException($"Missing payload resource: {resourceName}");
            using var output = File.Create(destination);
            input.CopyTo(output);

            var progress = Math.Max(1, (int)Math.Round((i + 1) / (double)resources.Length * 80));
            BeginInvoke(() =>
            {
                _progress.Value = progress;
                _status.Text = $"正在安装 {relativePath}";
            });
        }

        var exePath = Path.Combine(targetDir, ExeName);
        if (!File.Exists(exePath))
        {
            throw new FileNotFoundException($"{ExeName} was not found in the installer payload.", exePath);
        }

        BeginInvoke(() =>
        {
            _progress.Value = 84;
            _status.Text = "正在创建快捷方式。";
        });
        CreateStartMenuShortcuts(exePath, targetDir);

        BeginInvoke(() =>
        {
            _progress.Value = 90;
            _status.Text = "正在应用开机自启选项。";
        });
        SetStartup(startWithWindows, exePath);

        if (launchAfterInstall)
        {
            BeginInvoke(() =>
            {
                _progress.Value = 95;
                _status.Text = "正在启动 Yu Wallpaper。";
            });
            Process.Start(new ProcessStartInfo
            {
                FileName = exePath,
                WorkingDirectory = targetDir,
                UseShellExecute = true
            });
        }
    }

    private static string GetPayloadRelativePath(string resourceName)
    {
        var normalized = resourceName.Replace('\\', '/');
        const string prefix = "Payload/";
        if (!normalized.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Invalid payload resource name: {resourceName}");
        }

        var relativePath = normalized[prefix.Length..].Replace('/', Path.DirectorySeparatorChar);
        if (relativePath.Contains("..", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Invalid payload path: {relativePath}");
        }

        return relativePath;
    }

    private static void SetStartup(bool enabled, string exePath)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, true) ??
                        Registry.CurrentUser.CreateSubKey(RunKey, true);

        if (enabled)
        {
            if (CreateScheduledTask(exePath) || CreateStartupShortcut(exePath))
            {
                key.DeleteValue(StartupValueName, false);
            }
            else
            {
                key.SetValue(StartupValueName, $"\"{exePath}\"");
            }

            key.DeleteValue(LegacyStartupValueName, false);
        }
        else
        {
            DeleteScheduledTask();
            DeleteStartupShortcut();
            key.DeleteValue(StartupValueName, false);
            key.DeleteValue(LegacyStartupValueName, false);
        }
    }

    private static bool CreateScheduledTask(string exePath)
    {
        DeleteScheduledTask();
        var taskCommand = $"\\\"{exePath}\\\"";
        return RunSchtasks($"/Create /TN \"{StartupTaskName}\" /SC ONLOGON /TR \"{taskCommand}\" /RL LIMITED /F").ExitCode == 0;
    }

    private static void DeleteScheduledTask()
    {
        _ = RunSchtasks($"/Delete /TN \"{StartupTaskName}\" /F");
    }

    private static bool CreateStartupShortcut(string exePath)
    {
        try
        {
            DeleteStartupShortcut();
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType is null)
            {
                return false;
            }

            dynamic shell = Activator.CreateInstance(shellType)!;
            dynamic shortcut = shell.CreateShortcut(GetStartupShortcutPath());
            shortcut.TargetPath = exePath;
            shortcut.WorkingDirectory = Path.GetDirectoryName(exePath) ?? AppContext.BaseDirectory;
            shortcut.IconLocation = exePath;
            shortcut.Description = "Yu Wallpaper";
            shortcut.Save();
            Marshal.FinalReleaseComObject(shortcut);
            Marshal.FinalReleaseComObject(shell);
            return File.Exists(GetStartupShortcutPath());
        }
        catch
        {
            return false;
        }
    }

    private static void DeleteStartupShortcut()
    {
        try
        {
            var path = GetStartupShortcutPath();
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
        }
    }

    private static string GetStartupShortcutPath()
    {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), StartupShortcutName);
    }

    private static ProcessResult RunSchtasks(string arguments)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = "schtasks.exe",
                Arguments = arguments,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            });
            if (process is null)
            {
                return new ProcessResult(-1);
            }

            if (!process.WaitForExit(5000))
            {
                try
                {
                    process.Kill();
                }
                catch
                {
                }

                return new ProcessResult(-1);
            }

            _ = process.StandardOutput.ReadToEnd();
            _ = process.StandardError.ReadToEnd();
            return new ProcessResult(process.ExitCode);
        }
        catch
        {
            return new ProcessResult(-1);
        }
    }

    private sealed record ProcessResult(int ExitCode);

    private static void CreateStartMenuShortcuts(string exePath, string targetDir)
    {
        var programs = Environment.GetFolderPath(Environment.SpecialFolder.StartMenu);
        var shortcutDir = Path.Combine(programs, "Programs", DisplayName);
        Directory.CreateDirectory(shortcutDir);

        var shortcutPath = Path.Combine(shortcutDir, $"{DisplayName}.lnk");
        var shellType = Type.GetTypeFromProgID("WScript.Shell") ??
                        throw new InvalidOperationException("WScript.Shell is not available.");
        dynamic shell = Activator.CreateInstance(shellType)!;
        dynamic shortcut = shell.CreateShortcut(shortcutPath);
        shortcut.TargetPath = exePath;
        shortcut.WorkingDirectory = targetDir;
        shortcut.IconLocation = exePath;
        shortcut.Description = "Yu Wallpaper dynamic desktop HUD";
        shortcut.Save();

        Marshal.FinalReleaseComObject(shortcut);

        var uninstallPath = Path.Combine(targetDir, UninstallExeName);
        if (File.Exists(uninstallPath))
        {
            var uninstallShortcutPath = Path.Combine(shortcutDir, $"Uninstall {DisplayName}.lnk");
            shortcut = shell.CreateShortcut(uninstallShortcutPath);
            shortcut.TargetPath = uninstallPath;
            shortcut.WorkingDirectory = targetDir;
            shortcut.IconLocation = uninstallPath;
            shortcut.Description = "Uninstall Yu Wallpaper";
            shortcut.Save();
            Marshal.FinalReleaseComObject(shortcut);
        }

        Marshal.FinalReleaseComObject(shell);
    }

    private static void StopInstalledApp(string targetDir)
    {
        foreach (var process in Process.GetProcessesByName("YuWallpaper").Concat(Process.GetProcessesByName("HudWallpaper")))
        {
            try
            {
                var path = process.MainModule?.FileName;
                if (path is not null && path.StartsWith(targetDir, StringComparison.OrdinalIgnoreCase))
                {
                    process.Kill();
                    process.WaitForExit(3000);
                }
            }
            catch
            {
                // If Windows refuses access, the copy step will surface the real error.
            }
        }
    }

    private void SetBusy(bool busy)
    {
        _installButton.Enabled = !busy && _acceptTerms.Checked;
        _cancelButton.Enabled = !busy;
        _browseButton.Enabled = !busy;
        _termsButton.Enabled = !busy;
        _acceptTerms.Enabled = !busy;
        _installPath.Enabled = !busy;
        _startWithWindows.Enabled = !busy;
        _launchAfterInstall.Enabled = !busy;
        if (!busy && _progress.Value < 100)
        {
            _progress.Value = 0;
        }
    }
}

internal sealed class TermsForm : Form
{
    public TermsForm(string termsText)
    {
        Text = "Yu Wallpaper 使用条款";
        ClientSize = new Size(760, 620);
        MinimumSize = new Size(620, 480);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(22, 23, 21);
        ForeColor = Color.FromArgb(238, 228, 214);
        Font = new Font("Segoe UI", 9F);

        var textBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = Color.FromArgb(14, 15, 13),
            ForeColor = Color.FromArgb(238, 228, 214),
            Font = new Font("Consolas", 9F),
            Text = termsText,
            Location = new Point(18, 18),
            Size = new Size(ClientSize.Width - 36, ClientSize.Height - 74),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
        };

        var close = new Button
        {
            Text = "关闭",
            Size = new Size(92, 32),
            Location = new Point(ClientSize.Width - 110, ClientSize.Height - 44),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right
        };
        close.Click += (_, _) => Close();

        Controls.Add(textBox);
        Controls.Add(close);
    }
}
