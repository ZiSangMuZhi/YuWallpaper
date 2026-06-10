using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Management;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using LibreHardwareMonitor.Hardware;

namespace HudWallpaper.App;

internal sealed class SystemTelemetryCollector : IDisposable
{
    private static readonly TimeSpan MediaRefreshInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan ProcessRefreshInterval = TimeSpan.FromSeconds(2);

    private readonly PerformanceCounter? _cpuTotal;
    private readonly List<PerformanceCounter> _cpuCores = [];
    private readonly PerformanceCounter? _diskReadBytes;
    private readonly PerformanceCounter? _diskWriteBytes;
    private readonly HardwareSensors _sensors = new();
    private readonly NetworkSampler _network = new();
    private readonly AudioSampler _audioSampler = new();
    private readonly MediaSessionReader _media = new();
    private readonly string _cpuModel = SystemInfoReader.ReadCpuModel();
    private readonly IReadOnlyList<GpuDeviceInfo> _gpuDevices = SystemInfoReader.ReadGpuDevices();
    private readonly GpuPerformanceSampler _gpuPerformance = new();
    private readonly Dictionary<int, ProcessSample> _processSamples = [];
    private IReadOnlyList<object> _cachedProcesses = [];
    private MediaInfo _cachedMedia = new("NO MEDIA SESSION", "UNKNOWN ARTIST", "IDLE", null);
    private DateTimeOffset _lastMediaRead = DateTimeOffset.MinValue;
    private DateTimeOffset _lastProcessRead = DateTimeOffset.MinValue;
    private DateTimeOffset _lastMediaErrorLog = DateTimeOffset.MinValue;
    private string? _lastPublishedAlbumArt;
    private bool _audioAnalyzerEnabled = true;
    private bool _cachedMediaIncludesAlbumArt = true;
    private bool _disposed;

    public SystemTelemetryCollector()
    {
        _cpuTotal = CreateCounter("Processor", "% Processor Time", "_Total");
        _diskReadBytes = CreateCounter("PhysicalDisk", "Disk Read Bytes/sec", "_Total");
        _diskWriteBytes = CreateCounter("PhysicalDisk", "Disk Write Bytes/sec", "_Total");

        foreach (var instance in GetCpuInstances())
        {
            var counter = CreateCounter("Processor", "% Processor Time", instance);
            if (counter is not null)
            {
                _cpuCores.Add(counter);
            }
        }
    }

    public void Start()
    {
        _ = _cpuTotal?.NextValue();
        _ = _diskReadBytes?.NextValue();
        _ = _diskWriteBytes?.NextValue();
        foreach (var counter in _cpuCores)
        {
            _ = counter.NextValue();
        }

        try
        {
            _sensors.Start();
        }
        catch (Exception ex)
        {
            AppLog.Error("Hardware sensor start failed", ex);
        }

        if (_audioAnalyzerEnabled)
        {
            try
            {
                _audioSampler.Start();
            }
            catch (Exception ex)
            {
                AppLog.Error("Audio sampler start failed", ex);
            }
        }
    }

    public void SetAudioAnalyzerEnabled(bool enabled)
    {
        if (_audioAnalyzerEnabled == enabled)
        {
            return;
        }

        _audioAnalyzerEnabled = enabled;
        if (enabled)
        {
            _audioSampler.Start();
        }
        else
        {
            _audioSampler.Stop();
        }
    }

    public Task<object> CollectSystemAsync()
    {
        var memory = ReadMemory();
        var cpuUsage = ReadCounter(_cpuTotal);
        var coreValues = ReadCpuCores(cpuUsage);
        var sensorFrame = ReadSensors();
        var gpuUsage = ReadGpuPerformance();
        var gpus = MergeGpuData(sensorFrame.Gpus.Where(gpu => !SystemInfoReader.IsVirtualGpuName(gpu.Name)).ToArray(), _gpuDevices, gpuUsage);
        var networkAdapters = ReadNetwork();
        var storage = ReadStorage();
        var processes = ReadProcessWatch();

        return Task.FromResult<object>(new
        {
            source = "native",
            generatedAt = DateTimeOffset.UtcNow,
            cpu = new
            {
                model = _cpuModel,
                usage = cpuUsage,
                frequencyGHz = sensorFrame.CpuFrequencyMHz is null ? null : sensorFrame.CpuFrequencyMHz / 1000.0,
                voltage = sensorFrame.CpuVoltage,
                cores = coreValues.Length > 0 ? coreValues : new[] { cpuUsage }
            },
            memory = new
            {
                usage = memory.MemoryLoad,
                usedGb = (memory.TotalPhys - memory.AvailPhys) / 1024.0 / 1024.0 / 1024.0,
                totalGb = memory.TotalPhys / 1024.0 / 1024.0 / 1024.0,
                frequencyMHz = sensorFrame.MemoryFrequencyMHz
            },
            gpus = gpus.Select(gpu => new
            {
                name = gpu.Name,
                usage = gpu.Usage,
                clockMHz = gpu.ClockMHz,
                vramUsage = gpu.VramUsage,
                vramUsedGb = gpu.VramUsedGb,
                vramTotalGb = gpu.VramTotalGb,
                temperatureC = gpu.TemperatureC
            }).ToArray(),
            thermal = new
            {
                cpuTemperatureC = sensorFrame.CpuTemperatureC,
                gpus = gpus.Select(gpu => new
                {
                    name = gpu.Name,
                    temperatureC = gpu.TemperatureC
                }).ToArray()
            },
            storage,
            processes,
            networkAdapters = networkAdapters.Select(adapter => new
            {
                id = adapter.Id,
                name = adapter.Name,
                downMBps = adapter.DownBytesPerSecond / 1024.0 / 1024.0,
                upMBps = adapter.UpBytesPerSecond / 1024.0 / 1024.0
            }).ToArray()
        });
    }

    public async Task<object> CollectAudioAsync(bool includeAudioLevels, bool includeAlbumArt)
    {
        SetAudioAnalyzerEnabled(includeAudioLevels);
        var media = await ReadMediaCachedAsync(includeAlbumArt);
        if (!includeAlbumArt)
        {
            _lastPublishedAlbumArt = null;
        }

        var albumArtDataUrl = includeAlbumArt ? GetAlbumArtForFrame(media.AlbumArtDataUrl) : null;
        return new
        {
            source = "native",
            generatedAt = DateTimeOffset.UtcNow,
            volume = ReadVolume(),
            audio = new
            {
                title = media.Title,
                artist = media.Artist,
                state = media.PlaybackState,
                albumArtDataUrl
            },
            audioLevels = includeAudioLevels ? ReadAudioLevels() : null
        };
    }

    private object ReadStorage()
    {
        try
        {
            var drives = DriveInfo.GetDrives()
                .Where(drive => drive.IsReady && drive.DriveType == DriveType.Fixed && drive.TotalSize > 0)
                .OrderBy(drive => drive.Name, StringComparer.OrdinalIgnoreCase)
                .Select(drive =>
                {
                    var used = drive.TotalSize - drive.AvailableFreeSpace;
                    return new
                    {
                        name = drive.Name.TrimEnd('\\'),
                        label = string.IsNullOrWhiteSpace(drive.VolumeLabel) ? "LOCAL DISK" : drive.VolumeLabel,
                        format = drive.DriveFormat,
                        usedGb = used / 1024.0 / 1024.0 / 1024.0,
                        totalGb = drive.TotalSize / 1024.0 / 1024.0 / 1024.0,
                        usage = Math.Clamp(used * 100.0 / drive.TotalSize, 0, 100)
                    };
                })
                .ToArray();

            return new
            {
                readMBps = ReadCounter(_diskReadBytes) / 1024.0 / 1024.0,
                writeMBps = ReadCounter(_diskWriteBytes) / 1024.0 / 1024.0,
                drives
            };
        }
        catch (Exception ex)
        {
            AppLog.Error("Storage read failed", ex);
            return new
            {
                readMBps = 0.0,
                writeMBps = 0.0,
                drives = Array.Empty<object>()
            };
        }
    }

    private IReadOnlyList<object> ReadProcessWatch()
    {
        var now = DateTimeOffset.UtcNow;
        if (now - _lastProcessRead < ProcessRefreshInterval)
        {
            return _cachedProcesses;
        }

        var rows = new List<ProcessWatchRow>();
        var seen = new HashSet<int>();
        foreach (var process in Process.GetProcesses())
        {
            try
            {
                using (process)
                {
                    var id = process.Id;
                    var name = process.ProcessName;
                    var cpuTime = process.TotalProcessorTime;
                    var memoryMb = process.WorkingSet64 / 1024.0 / 1024.0;
                    seen.Add(id);

                    var cpuPercent = 0.0;
                    if (_processSamples.TryGetValue(id, out var previous))
                    {
                        var elapsedMs = Math.Max(1, (now - previous.Timestamp).TotalMilliseconds);
                        var cpuDeltaMs = Math.Max(0, (cpuTime - previous.CpuTime).TotalMilliseconds);
                        cpuPercent = Math.Clamp(cpuDeltaMs / elapsedMs / Math.Max(1, Environment.ProcessorCount) * 100.0, 0, 100);
                    }

                    _processSamples[id] = new ProcessSample(cpuTime, now);
                    rows.Add(new ProcessWatchRow(id, name, cpuPercent, memoryMb));
                }
            }
            catch
            {
                // Some protected or short-lived processes cannot be read.
            }
        }

        foreach (var stale in _processSamples.Keys.Where(id => !seen.Contains(id)).ToArray())
        {
            _processSamples.Remove(stale);
        }

        _lastProcessRead = now;
        _cachedProcesses = rows
            .OrderByDescending(row => row.CpuPercent)
            .ThenByDescending(row => row.MemoryMb)
            .Take(6)
            .Select(row => new
            {
                pid = row.Pid,
                name = row.Name,
                cpuPercent = row.CpuPercent,
                memoryMb = row.MemoryMb
            })
            .Cast<object>()
            .ToArray();
        return _cachedProcesses;
    }

    private MemoryStatus ReadMemory()
    {
        try
        {
            return NativeMemory.GetMemoryStatus();
        }
        catch (Exception ex)
        {
            AppLog.Error("Memory read failed", ex);
            return new MemoryStatus();
        }
    }

    private double[] ReadCpuCores(double fallback)
    {
        try
        {
            var values = _cpuCores.Select(ReadCounter).ToArray();
            return values.Length == 0 ? [fallback] : values;
        }
        catch (Exception ex)
        {
            AppLog.Error("CPU core read failed", ex);
            return [fallback];
        }
    }

    private SensorFrame ReadSensors()
    {
        try
        {
            return _sensors.Read();
        }
        catch (Exception ex)
        {
            AppLog.Error("Hardware sensor read failed", ex);
            return new SensorFrame(null, null, null, ReadMemoryFrequencyFallback(), []);
        }
    }

    private async Task<MediaInfo> ReadMediaAsync(bool includeAlbumArt)
    {
        try
        {
            return await _media.ReadAsync(includeAlbumArt).WaitAsync(TimeSpan.FromMilliseconds(1200));
        }
        catch (Exception ex)
        {
            LogMediaError(ex);
            return new MediaInfo("MEDIA ACCESS UNAVAILABLE", "UNKNOWN ARTIST", "OFFLINE", null);
        }
    }

    private void LogMediaError(Exception ex)
    {
        var now = DateTimeOffset.UtcNow;
        if (now - _lastMediaErrorLog < TimeSpan.FromMinutes(1))
        {
            return;
        }

        _lastMediaErrorLog = now;
        AppLog.Error("Media session read failed", ex);
    }

    private async Task<MediaInfo> ReadMediaCachedAsync(bool includeAlbumArt)
    {
        var now = DateTimeOffset.UtcNow;
        if (_cachedMediaIncludesAlbumArt == includeAlbumArt && now - _lastMediaRead < MediaRefreshInterval)
        {
            return _cachedMedia;
        }

        _cachedMedia = await ReadMediaAsync(includeAlbumArt);
        _cachedMediaIncludesAlbumArt = includeAlbumArt;
        _lastMediaRead = now;
        return _cachedMedia;
    }

    private string? GetAlbumArtForFrame(string? albumArtDataUrl)
    {
        if (string.IsNullOrWhiteSpace(albumArtDataUrl))
        {
            _lastPublishedAlbumArt = null;
            return null;
        }

        if (string.Equals(albumArtDataUrl, _lastPublishedAlbumArt, StringComparison.Ordinal))
        {
            return null;
        }

        _lastPublishedAlbumArt = albumArtDataUrl;
        return albumArtDataUrl;
    }

    private double ReadGpuPerformance()
    {
        try
        {
            return _gpuPerformance.Sample();
        }
        catch (Exception ex)
        {
            AppLog.Error("GPU performance read failed", ex);
            return 0;
        }
    }

    private IReadOnlyList<NetworkSample> ReadNetwork()
    {
        try
        {
            return _network.Sample();
        }
        catch (Exception ex)
        {
            AppLog.Error("Network read failed", ex);
            return [];
        }
    }

    private double ReadVolume()
    {
        try
        {
            return _audioSampler.MasterVolumePercent;
        }
        catch (Exception ex)
        {
            AppLog.Error("Volume read failed", ex);
            return 0;
        }
    }

    private double[] ReadAudioLevels()
    {
        try
        {
            return _audioSampler.GetLevels();
        }
        catch (Exception ex)
        {
            AppLog.Error("Audio levels read failed", ex);
            return new double[64];
        }
    }

    private static IReadOnlyList<SensorGpu> MergeGpuData(IReadOnlyList<SensorGpu> sensorGpus, IReadOnlyList<GpuDeviceInfo> gpuDevices, double performanceUsage)
    {
        if (sensorGpus.Count == 0 && gpuDevices.Count == 0)
        {
            return [];
        }

        var unmatchedDevices = gpuDevices.ToList();
        var result = new List<SensorGpu>();
        foreach (var sensor in sensorGpus)
        {
            var device = FindBestGpuDevice(sensor.Name, unmatchedDevices);
            if (device is not null)
            {
                unmatchedDevices.Remove(device);
            }

            var usage = sensor.HasUsageSensor ? sensor.Usage : 0;
            var total = NormalizeVramTotalGb(sensor.VramTotalGb, device?.AdapterRamGb);
            result.Add(new SensorGpu(
                device?.Name ?? sensor.Name,
                Math.Clamp(usage, 0, 100),
                sensor.ClockMHz,
                sensor.HasVramUsageSensor ? sensor.VramUsage : 0,
                total,
                sensor.VramUsedGb,
                sensor.TemperatureC,
                sensor.HasUsageSensor,
                sensor.HasVramUsageSensor));
        }

        foreach (var device in unmatchedDevices)
        {
            var hasGlobalFallback = sensorGpus.Count == 0 && gpuDevices.Count == 1;
            result.Add(new SensorGpu(
                device.Name,
                Math.Clamp(hasGlobalFallback ? performanceUsage : 0, 0, 100),
                0,
                0,
                NormalizeVramTotalGb(null, device.AdapterRamGb),
                null,
                null,
                hasGlobalFallback,
                false));
        }

        return result
            .Where(gpu => !SystemInfoReader.IsVirtualGpuName(gpu.Name))
            .OrderBy(gpu => GetGpuDisplayRank(gpu.Name))
            .ThenBy(gpu => gpu.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static GpuDeviceInfo? FindBestGpuDevice(string sensorName, IReadOnlyList<GpuDeviceInfo> devices)
    {
        var bestScore = 0;
        GpuDeviceInfo? bestDevice = null;
        foreach (var device in devices)
        {
            var score = ScoreGpuNameMatch(sensorName, device.Name);
            if (score > bestScore)
            {
                bestScore = score;
                bestDevice = device;
            }
        }

        return bestScore >= 100 ? bestDevice : null;
    }

    private static int ScoreGpuNameMatch(string leftName, string rightName)
    {
        var left = NormalizeGpuName(leftName);
        var right = NormalizeGpuName(rightName);
        if (left.Length == 0 || right.Length == 0)
        {
            return 0;
        }

        if (left == right)
        {
            return 1000;
        }

        var score = 0;
        if (left.Contains(right, StringComparison.Ordinal) || right.Contains(left, StringComparison.Ordinal))
        {
            score += 500;
        }

        var leftVendor = GetGpuVendor(left);
        var rightVendor = GetGpuVendor(right);
        if (leftVendor.Length > 0 && leftVendor == rightVendor)
        {
            score += 100;
        }

        var rightTokens = GpuNameTokens(right).ToHashSet(StringComparer.Ordinal);
        foreach (var token in GpuNameTokens(left))
        {
            if (!rightTokens.Contains(token))
            {
                continue;
            }

            score += token.Any(char.IsDigit) ? 80 : 15;
            if (token.Length >= 3)
            {
                score += 5;
            }
        }

        return score;
    }

    private static string NormalizeGpuName(string value)
    {
        value = value
            .ToUpperInvariant()
            .Replace("(TM)", " ", StringComparison.Ordinal)
            .Replace("(R)", " ", StringComparison.Ordinal)
            .Replace("™", " ", StringComparison.Ordinal)
            .Replace("®", " ", StringComparison.Ordinal);

        var chars = value.Select(c => char.IsLetterOrDigit(c) ? c : ' ').ToArray();
        return string.Join(' ', new string(chars).Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private static IEnumerable<string> GpuNameTokens(string normalizedName)
    {
        string[] ignored =
        [
            "TM",
            "R",
            "GPU",
            "ADAPTER",
            "DISPLAY"
        ];

        return normalizedName
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(token => !ignored.Contains(token, StringComparer.Ordinal));
    }

    private static string GetGpuVendor(string normalizedName)
    {
        if (normalizedName.Contains("NVIDIA", StringComparison.Ordinal) ||
            normalizedName.Contains("GEFORCE", StringComparison.Ordinal) ||
            normalizedName.Contains("RTX", StringComparison.Ordinal))
        {
            return "NVIDIA";
        }

        if (normalizedName.Contains("AMD", StringComparison.Ordinal) ||
            normalizedName.Contains("RADEON", StringComparison.Ordinal))
        {
            return "AMD";
        }

        if (normalizedName.Contains("INTEL", StringComparison.Ordinal) ||
            normalizedName.Contains("IRIS", StringComparison.Ordinal) ||
            normalizedName.Contains("UHD", StringComparison.Ordinal))
        {
            return "INTEL";
        }

        return string.Empty;
    }

    private static int GetGpuDisplayRank(string name)
    {
        var value = NormalizeGpuName(name);
        if (value.Contains("NVIDIA", StringComparison.Ordinal) ||
            value.Contains("GEFORCE", StringComparison.Ordinal) ||
            value.Contains("RTX", StringComparison.Ordinal) ||
            value.Contains("RADEON RX", StringComparison.Ordinal))
        {
            return 0;
        }

        if (value.Contains("GRAPHICS", StringComparison.Ordinal) ||
            value.Contains("INTEL", StringComparison.Ordinal) ||
            value.Contains("IRIS", StringComparison.Ordinal) ||
            value.Contains("UHD", StringComparison.Ordinal))
        {
            return 2;
        }

        return 1;
    }

    private static double NormalizeVramTotalGb(double? sensorValue, double? fallbackGb)
    {
        var value = sensorValue.GetValueOrDefault();
        if (value > 0)
        {
            if (value > 256)
            {
                return Math.Clamp(value / 1024.0, 1, 256);
            }

            return Math.Clamp(value, 1, 256);
        }

        return Math.Clamp(fallbackGb.GetValueOrDefault(1), 1, 256);
    }

    private static double? ReadMemoryFrequencyFallback()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Speed FROM Win32_PhysicalMemory");
            var speeds = searcher.Get()
                .Cast<ManagementObject>()
                .Select(m => Convert.ToDouble(m["Speed"]))
                .Where(v => v > 0)
                .ToArray();
            return speeds.Length == 0 ? null : speeds.Average();
        }
        catch
        {
            return null;
        }
    }

    private static IEnumerable<string> GetCpuInstances()
    {
        try
        {
            var category = new PerformanceCounterCategory("Processor");
            return category.GetInstanceNames()
                .Where(name => name != "_Total")
                .OrderBy(name => int.TryParse(name, out var n) ? n : int.MaxValue)
                .ToArray();
        }
        catch
        {
            return [];
        }
    }

    private static PerformanceCounter? CreateCounter(string category, string counter, string instance)
    {
        try
        {
            return new PerformanceCounter(category, counter, instance, true);
        }
        catch
        {
            return null;
        }
    }

    private static double ReadCounter(PerformanceCounter? counter)
    {
        if (counter is null)
        {
            return 0;
        }

        try
        {
            return Math.Clamp(counter.NextValue(), 0, 100);
        }
        catch
        {
            return 0;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _cpuTotal?.Dispose();
        _diskReadBytes?.Dispose();
        _diskWriteBytes?.Dispose();
        foreach (var counter in _cpuCores)
        {
            counter.Dispose();
        }

        _sensors.Dispose();
        _audioSampler.Dispose();
    }
}

internal sealed record ProcessSample(TimeSpan CpuTime, DateTimeOffset Timestamp);

internal sealed record ProcessWatchRow(int Pid, string Name, double CpuPercent, double MemoryMb);

internal sealed record GpuDeviceInfo(string Name, double? AdapterRamGb);

internal sealed record HardwareSensor(HardwareType HardwareType, string HardwareName, ISensor Sensor);

internal static class SystemInfoReader
{
    public static string ReadCpuModel()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name FROM Win32_Processor");
            return searcher.Get()
                .Cast<ManagementObject>()
                .Select(m => Convert.ToString(m["Name"])?.Trim())
                .FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)) ?? "UNKNOWN CPU";
        }
        catch
        {
            return "UNKNOWN CPU";
        }
    }

    public static IReadOnlyList<GpuDeviceInfo> ReadGpuDevices()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name, AdapterRAM FROM Win32_VideoController");
            return searcher.Get()
                .Cast<ManagementObject>()
                .Select(m =>
                {
                    var name = Convert.ToString(m["Name"])?.Trim();
                    var adapterRamGb = TryReadAdapterRamGb(m["AdapterRAM"]);
                    return string.IsNullOrWhiteSpace(name) ? null : new GpuDeviceInfo(name, adapterRamGb);
                })
                .Where(v => v is not null)
                .Where(v => !IsVirtualGpuName(v!.Name))
                .GroupBy(v => v!.Name, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First()!)
                .ToArray();
        }
        catch
        {
            return [];
        }
    }

    private static double? TryReadAdapterRamGb(object? adapterRam)
    {
        try
        {
            if (adapterRam is null)
            {
                return null;
            }

            var bytes = Convert.ToDouble(adapterRam);
            return bytes <= 0 ? null : bytes / 1024.0 / 1024.0 / 1024.0;
        }
        catch
        {
            return null;
        }
    }

    public static bool IsVirtualGpuName(string name)
    {
        var value = name.ToUpperInvariant();
        string[] virtualMarkers =
        [
            "MICROSOFT BASIC DISPLAY",
            "MICROSOFT BASIC RENDER",
            "MICROSOFT REMOTE DISPLAY",
            "REMOTE DISPLAY",
            "VIRTUAL DISPLAY",
            "VIRTUAL RENDER",
            "INDIRECT DISPLAY",
            "RDP",
            "HYPER-V",
            "VMWARE",
            "VBOX",
            "VIRTUALBOX",
            "PARSEC",
            "SPACEDESK",
            "DUMMY",
            "MIRROR DRIVER"
        ];
        return virtualMarkers.Any(value.Contains);
    }
}

internal sealed class GpuPerformanceSampler : IDisposable
{
    private readonly List<PerformanceCounter> _counters = [];

    public GpuPerformanceSampler()
    {
        try
        {
            var category = new PerformanceCounterCategory("GPU Engine");
            foreach (var instance in category.GetInstanceNames().Where(i => i.Contains("engtype_3D", StringComparison.OrdinalIgnoreCase)))
            {
                var counter = CreateCounter("GPU Engine", "Utilization Percentage", instance);
                if (counter is not null)
                {
                    _ = counter.NextValue();
                    _counters.Add(counter);
                }
            }
        }
        catch
        {
            // GPU performance counters are optional.
        }
    }

    public double Sample()
    {
        if (_counters.Count == 0)
        {
            return 0;
        }

        var value = _counters.Sum(counter =>
        {
            try
            {
                return counter.NextValue();
            }
            catch
            {
                return 0;
            }
        });
        return Math.Clamp(value, 0, 100);
    }

    private static PerformanceCounter? CreateCounter(string category, string counter, string instance)
    {
        try
        {
            return new PerformanceCounter(category, counter, instance, true);
        }
        catch
        {
            return null;
        }
    }

    public void Dispose()
    {
        foreach (var counter in _counters)
        {
            counter.Dispose();
        }
    }
}

internal sealed record SensorGpu(
    string Name,
    double Usage,
    double ClockMHz,
    double VramUsage,
    double VramTotalGb,
    double? VramUsedGb,
    double? TemperatureC,
    bool HasUsageSensor,
    bool HasVramUsageSensor);

internal sealed record SensorFrame(
    double? CpuFrequencyMHz,
    double? CpuVoltage,
    double? CpuTemperatureC,
    double? MemoryFrequencyMHz,
    IReadOnlyList<SensorGpu> Gpus);

internal sealed class HardwareSensors : IDisposable
{
    private readonly Computer _computer = new()
    {
        IsCpuEnabled = true,
        IsGpuEnabled = true,
        IsMemoryEnabled = true,
        IsMotherboardEnabled = true,
        IsControllerEnabled = true
    };

    private bool _started;

    public void Start()
    {
        if (_started)
        {
            return;
        }

        _started = true;
        _computer.Open();
    }

    public SensorFrame Read()
    {
        if (!_started)
        {
            Start();
        }

        foreach (var hardware in _computer.Hardware)
        {
            hardware.Update();
            foreach (var subHardware in hardware.SubHardware)
            {
                subHardware.Update();
            }
        }

        var sensorRecords = _computer.Hardware
            .SelectMany(Flatten)
            .SelectMany(h => h.Sensors.Select(sensor => new HardwareSensor(h.HardwareType, h.Name, sensor)))
            .ToArray();
        var cpuSensors = _computer.Hardware
            .Where(h => h.HardwareType == HardwareType.Cpu)
            .SelectMany(Flatten)
            .SelectMany(h => h.Sensors)
            .ToArray();
        var cpuFrequency = cpuSensors
            .Where(s => s.SensorType == SensorType.Clock && s.Name.Contains("CPU", StringComparison.OrdinalIgnoreCase))
            .Select(s => (double?)s.Value)
            .Where(v => v is > 0)
            .DefaultIfEmpty()
            .Average();
        var cpuVoltage = cpuSensors
            .Where(s => s.SensorType == SensorType.Voltage && (s.Name.Contains("CPU", StringComparison.OrdinalIgnoreCase) || s.Name.Contains("Core", StringComparison.OrdinalIgnoreCase)))
            .Select(s => (double?)s.Value)
            .Where(v => v is > 0)
            .DefaultIfEmpty()
            .Average();
        var cpuTemperature = ReadCpuPackageTemperature(cpuSensors, sensorRecords);
        var memoryFrequency = ReadMemoryFrequencyMHz();
        var gpus = _computer.Hardware
            .Where(h => h.HardwareType is HardwareType.GpuAmd or HardwareType.GpuNvidia or HardwareType.GpuIntel)
            .Select(ReadGpu)
            .ToArray();

        return new SensorFrame(cpuFrequency, cpuVoltage, cpuTemperature, memoryFrequency, gpus);
    }

    private static IEnumerable<IHardware> Flatten(IHardware hardware)
    {
        yield return hardware;
        foreach (var child in hardware.SubHardware.SelectMany(Flatten))
        {
            yield return child;
        }
    }

    private static double? ReadCpuPackageTemperature(IReadOnlyList<ISensor> cpuSensors, IReadOnlyList<HardwareSensor> sensorRecords)
    {
        static bool Plausible(ISensor sensor) => sensor.Value is > 0 and < 130;

        string[][] priorityGroups =
        [
            ["CPU Package", "Package", "Tctl/Tdie", "Tdie", "Tctl"],
            ["Core Max", "Core Average", "CCD"],
            ["CPU", "Core"]
        ];

        foreach (var group in priorityGroups)
        {
            var values = cpuSensors
                .Where(sensor => sensor.SensorType == SensorType.Temperature && Plausible(sensor))
                .Where(sensor => group.Any(marker => sensor.Name.Contains(marker, StringComparison.OrdinalIgnoreCase)))
                .Select(sensor => (double?)sensor.Value)
                .Where(value => value is > 0 and < 130)
                .ToArray();
            if (values.Length > 0)
            {
                return values.Max();
            }
        }

        var fallback = cpuSensors
            .Where(sensor => sensor.SensorType == SensorType.Temperature && Plausible(sensor))
            .Select(sensor => (double?)sensor.Value)
            .DefaultIfEmpty()
            .Max();
        if (fallback is > 0)
        {
            return fallback;
        }

        string[] cpuMarkers =
        [
            "CPU",
            "Package",
            "Tctl",
            "Tdie",
            "P-Core",
            "E-Core",
            "CCD",
            "PECI"
        ];

        return sensorRecords
            .Where(record => record.HardwareType is not HardwareType.GpuAmd and not HardwareType.GpuNvidia and not HardwareType.GpuIntel)
            .Where(record => record.Sensor.SensorType == SensorType.Temperature && Plausible(record.Sensor))
            .Where(record =>
                cpuMarkers.Any(marker => record.Sensor.Name.Contains(marker, StringComparison.OrdinalIgnoreCase)) ||
                cpuMarkers.Any(marker => record.HardwareName.Contains(marker, StringComparison.OrdinalIgnoreCase)))
            .Select(record => (double?)record.Sensor.Value)
            .DefaultIfEmpty()
            .Max();
    }

    private static SensorGpu ReadGpu(IHardware gpu)
    {
        gpu.Update();
        var sensors = gpu.Sensors;
        var usageSensor = sensors.FirstOrDefault(s => s.SensorType == SensorType.Load && s.Name.Contains("Core", StringComparison.OrdinalIgnoreCase)) ??
                          sensors.FirstOrDefault(s => s.SensorType == SensorType.Load && s.Name.Contains("D3D", StringComparison.OrdinalIgnoreCase)) ??
                          sensors.FirstOrDefault(s => s.SensorType == SensorType.Load && !s.Name.Contains("Memory", StringComparison.OrdinalIgnoreCase));
        var usage = usageSensor?.Value ?? 0;
        var clock = sensors.FirstOrDefault(s => s.SensorType == SensorType.Clock && s.Name.Contains("Core", StringComparison.OrdinalIgnoreCase))?.Value ??
                    sensors.FirstOrDefault(s => s.SensorType == SensorType.Clock)?.Value ??
                    0;
        var usedMemoryRaw = sensors.FirstOrDefault(s => s.SensorType == SensorType.SmallData && s.Name.Contains("Memory Used", StringComparison.OrdinalIgnoreCase))?.Value;
        var totalMemoryRaw = sensors.FirstOrDefault(s => s.SensorType == SensorType.SmallData && s.Name.Contains("Memory Total", StringComparison.OrdinalIgnoreCase))?.Value;
        var usedMemoryGb = NormalizeSmallDataToGb(usedMemoryRaw);
        var totalMemoryGb = NormalizeSmallDataToGb(totalMemoryRaw);
        var memoryLoadSensor = sensors.FirstOrDefault(s => s.SensorType == SensorType.Load &&
                                                           s.Name.Contains("Memory", StringComparison.OrdinalIgnoreCase) &&
                                                           !s.Name.Contains("Controller", StringComparison.OrdinalIgnoreCase));
        var temperature = sensors.FirstOrDefault(s => s.SensorType == SensorType.Temperature &&
                                                      (s.Name.Contains("Hot Spot", StringComparison.OrdinalIgnoreCase) ||
                                                       s.Name.Contains("Core", StringComparison.OrdinalIgnoreCase) ||
                                                       s.Name.Contains("GPU", StringComparison.OrdinalIgnoreCase)))?.Value;
        var hasMemoryUsage = usedMemoryGb is >= 0 && totalMemoryGb is > 0;
        var vramUsage = hasMemoryUsage ? usedMemoryGb!.Value / totalMemoryGb!.Value * 100 :
                        memoryLoadSensor?.Value ??
                        0;

        return new SensorGpu(
            gpu.Name,
            Math.Clamp(usage, 0, 100),
            Math.Max(0, clock),
            Math.Clamp(vramUsage, 0, 100),
            Math.Max(1, totalMemoryGb ?? 1),
            usedMemoryGb,
            temperature is > 0 and < 130 ? temperature : null,
            usageSensor is not null,
            hasMemoryUsage || memoryLoadSensor is not null);
    }

    private static double? NormalizeSmallDataToGb(float? value)
    {
        if (value is null or <= 0)
        {
            return null;
        }

        // LibreHardwareMonitor GPU memory SmallData is typically MB. Values
        // below 256 are already plausible GB-style totals.
        return value > 256 ? value.Value / 1024.0 : value.Value;
    }

    private static double? ReadMemoryFrequencyMHz()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Speed FROM Win32_PhysicalMemory");
            var speeds = searcher.Get()
                .Cast<ManagementObject>()
                .Select(m => Convert.ToDouble(m["Speed"]))
                .Where(v => v > 0)
                .ToArray();
            return speeds.Length == 0 ? null : speeds.Average();
        }
        catch
        {
            return null;
        }
    }

    public void Dispose()
    {
        if (_started)
        {
            _computer.Close();
        }
    }
}
