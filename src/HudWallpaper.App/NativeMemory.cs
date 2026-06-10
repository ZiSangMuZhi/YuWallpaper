using System;
using System.Runtime.InteropServices;

namespace HudWallpaper.App;

internal static class NativeMemory
{
    public static ulong GetTotalPhysicalMemory()
    {
        return GetMemoryStatus().TotalPhys;
    }

    public static MemoryStatus GetMemoryStatus()
    {
        var status = new MemoryStatus
        {
            Length = (uint)Marshal.SizeOf<MemoryStatus>()
        };
        return GlobalMemoryStatusEx(ref status) ? status : new MemoryStatus();
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus lpBuffer);
}

[StructLayout(LayoutKind.Sequential)]
internal struct MemoryStatus
{
    public uint Length;
    public uint MemoryLoad;
    public ulong TotalPhys;
    public ulong AvailPhys;
    public ulong TotalPageFile;
    public ulong AvailPageFile;
    public ulong TotalVirtual;
    public ulong AvailVirtual;
    public ulong AvailExtendedVirtual;
}
