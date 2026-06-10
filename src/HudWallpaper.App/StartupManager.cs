using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace HudWallpaper.App;

internal static class StartupManager
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "YuWallpaper";
    private const string LegacyValueName = "HudWallpaper";
    private const string TaskName = "Yu Wallpaper";
    private const string ShortcutName = "Yu Wallpaper.lnk";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, false);
        return ScheduledTaskExists() || StartupShortcutExists() || key?.GetValue(ValueName) is string;
    }

    public static bool SetEnabled(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, true) ??
                            Registry.CurrentUser.CreateSubKey(RunKey, true);

            if (enabled)
            {
                var exePath = Environment.ProcessPath;
                if (string.IsNullOrWhiteSpace(exePath))
                {
                    return false;
                }

                var taskOk = CreateScheduledTask(exePath);
                var shortcutOk = taskOk || CreateStartupShortcut(exePath);
                if (!shortcutOk)
                {
                    key.SetValue(ValueName, $"\"{exePath}\"");
                }
                else
                {
                    key.DeleteValue(ValueName, false);
                }

                key.DeleteValue(LegacyValueName, false);
            }
            else
            {
                DeleteScheduledTask();
                DeleteStartupShortcut();
                key.DeleteValue(ValueName, false);
                key.DeleteValue(LegacyValueName, false);
            }

            return IsEnabled() == enabled;
        }
        catch (Exception ex)
        {
            AppLog.Error("Startup setting failed", ex);
            return false;
        }
    }

    private static bool ScheduledTaskExists()
    {
        return RunSchtasks($"/Query /TN \"{TaskName}\"").ExitCode == 0;
    }

    private static bool CreateScheduledTask(string exePath)
    {
        DeleteScheduledTask();
        var taskCommand = $"\\\"{exePath}\\\"";
        var result = RunSchtasks($"/Create /TN \"{TaskName}\" /SC ONLOGON /TR \"{taskCommand}\" /RL LIMITED /F");
        if (result.ExitCode != 0)
        {
            AppLog.Error($"Scheduled startup task creation failed: {result.Error}{result.Output}");
        }

        return result.ExitCode == 0;
    }

    private static void DeleteScheduledTask()
    {
        _ = RunSchtasks($"/Delete /TN \"{TaskName}\" /F");
    }

    private static bool StartupShortcutExists()
    {
        return File.Exists(GetStartupShortcutPath());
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
            return StartupShortcutExists();
        }
        catch (Exception ex)
        {
            AppLog.Error("Startup shortcut creation failed", ex);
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
        catch (Exception ex)
        {
            AppLog.Error("Startup shortcut deletion failed", ex);
        }
    }

    private static string GetStartupShortcutPath()
    {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), ShortcutName);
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
                return new ProcessResult(-1, "", "schtasks.exe could not be started.");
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

                return new ProcessResult(-1, "", "schtasks.exe timed out.");
            }

            var output = process.StandardOutput.ReadToEnd();
            var error = process.StandardError.ReadToEnd();
            return new ProcessResult(process.ExitCode, output, error);
        }
        catch (Exception ex)
        {
            return new ProcessResult(-1, "", ex.ToString());
        }
    }

    private sealed record ProcessResult(int ExitCode, string Output, string Error);
}
