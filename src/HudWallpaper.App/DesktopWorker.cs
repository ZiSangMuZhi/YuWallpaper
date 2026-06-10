using System;
using System.Runtime.InteropServices;

namespace HudWallpaper.App;

internal static class DesktopWorker
{
    private const int WM_SPAWN_WORKERW = 0x052C;
    private const int GWL_STYLE = -16;
    private const long WS_CHILD = 0x40000000L;
    private const long WS_POPUP = 0x80000000L;
    private const long WS_CLIPSIBLINGS = 0x04000000L;
    private const long WS_CLIPCHILDREN = 0x02000000L;
    private static readonly IntPtr HwndBottom = new(1);
    private static readonly IntPtr HwndTop = new(0);

    public static void AttachToDesktop(IntPtr wallpaperWindow, string mode)
    {
        var progman = FindWindow("Progman", null);
        if (progman == IntPtr.Zero)
        {
            return;
        }

        SendMessageTimeout(
            progman,
            WM_SPAWN_WORKERW,
            IntPtr.Zero,
            IntPtr.Zero,
            SendMessageTimeoutFlags.SMTO_NORMAL,
            1000,
            out _);

        var shellViewHost = FindShellViewHost();
        var target = string.Equals(mode, "standard", StringComparison.OrdinalIgnoreCase)
            ? FindWallpaperWorker(shellViewHost)
            : shellViewHost;
        if (target == IntPtr.Zero)
        {
            target = progman;
        }

        SetParent(wallpaperWindow, target);
        ApplyChildWindowStyle(wallpaperWindow);
        ShowWindow(target, ShowWindowCommand.SW_SHOW);
        var targetBounds = GetWindowBounds(target);
        var targetWidth = Math.Max(1, targetBounds.Right - targetBounds.Left);
        var targetHeight = Math.Max(1, targetBounds.Bottom - targetBounds.Top);
        if (string.Equals(mode, "standard", StringComparison.OrdinalIgnoreCase))
        {
            SetWindowPos(wallpaperWindow, HwndBottom, 0, 0, targetWidth, targetHeight, SetWindowPosFlags.SWP_NOACTIVATE);
        }
        else
        {
            SetWindowPos(wallpaperWindow, HwndTop, 0, 0, targetWidth, targetHeight, SetWindowPosFlags.SWP_NOACTIVATE);
        }
    }

    public static void DetachFromDesktop(IntPtr wallpaperWindow)
    {
        if (wallpaperWindow == IntPtr.Zero)
        {
            return;
        }

        ShowWindow(wallpaperWindow, ShowWindowCommand.SW_HIDE);
        ApplyPopupWindowStyle(wallpaperWindow);
        SetParent(wallpaperWindow, IntPtr.Zero);
    }

    private static void ApplyChildWindowStyle(IntPtr hwnd)
    {
        var style = GetWindowLongPtr(hwnd, GWL_STYLE).ToInt64();
        style &= ~WS_POPUP;
        style |= WS_CHILD | WS_CLIPSIBLINGS | WS_CLIPCHILDREN;
        SetWindowLongPtr(hwnd, GWL_STYLE, new IntPtr(style));
    }

    private static void ApplyPopupWindowStyle(IntPtr hwnd)
    {
        var style = GetWindowLongPtr(hwnd, GWL_STYLE).ToInt64();
        style &= ~WS_CHILD;
        style |= WS_POPUP;
        SetWindowLongPtr(hwnd, GWL_STYLE, new IntPtr(style));
    }

    private static Rect GetWindowBounds(IntPtr hwnd)
    {
        return GetWindowRect(hwnd, out var rect)
            ? rect
            : new Rect { Left = 0, Top = 0, Right = GetSystemMetrics(SystemMetric.SM_CXVIRTUALSCREEN), Bottom = GetSystemMetrics(SystemMetric.SM_CYVIRTUALSCREEN) };
    }

    private static IntPtr FindOverlayWorkerW()
    {
        var result = IntPtr.Zero;

        EnumWindows((topHandle, _) =>
        {
            var shellView = FindWindowEx(topHandle, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (shellView == IntPtr.Zero)
            {
                return true;
            }

            result = FindWindowEx(IntPtr.Zero, topHandle, "WorkerW", null);
            return result == IntPtr.Zero;
        }, IntPtr.Zero);

        return result;
    }

    private static IntPtr FindWallpaperWorker(IntPtr shellViewHost)
    {
        if (shellViewHost != IntPtr.Zero)
        {
            var childWorker = FindWindowEx(shellViewHost, IntPtr.Zero, "WorkerW", null);
            if (childWorker != IntPtr.Zero)
            {
                return childWorker;
            }
        }

        return FindOverlayWorkerW();
    }

    private static IntPtr FindShellViewHost()
    {
        var result = IntPtr.Zero;

        EnumWindows((topHandle, _) =>
        {
            var shellView = FindWindowEx(topHandle, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (shellView == IntPtr.Zero)
            {
                return true;
            }

            result = topHandle;
            return false;
        }, IntPtr.Zero);

        return result;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr FindWindow(string lpClassName, string? lpWindowName);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string? lpszWindow);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(
        IntPtr hWnd,
        IntPtr hWndInsertAfter,
        int x,
        int y,
        int cx,
        int cy,
        SetWindowPosFlags flags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool ShowWindow(IntPtr hWnd, ShowWindowCommand nCmdShow);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetWindowRect(IntPtr hWnd, out Rect lpRect);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetSystemMetrics(SystemMetric nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SendMessageTimeout(
        IntPtr hWnd,
        int msg,
        IntPtr wParam,
        IntPtr lParam,
        SendMessageTimeoutFlags flags,
        int timeout,
        out IntPtr result);

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [Flags]
    private enum SendMessageTimeoutFlags
    {
        SMTO_NORMAL = 0x0000
    }

    [Flags]
    private enum SetWindowPosFlags
    {
        SWP_NOACTIVATE = 0x0010
    }

    private enum ShowWindowCommand
    {
        SW_HIDE = 0,
        SW_SHOW = 5
    }

    private enum SystemMetric
    {
        SM_CXVIRTUALSCREEN = 78,
        SM_CYVIRTUALSCREEN = 79
    }

    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
