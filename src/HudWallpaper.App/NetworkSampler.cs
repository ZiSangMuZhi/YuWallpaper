using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.NetworkInformation;

namespace HudWallpaper.App;

internal sealed record NetworkSample(string Id, string Name, long DownBytesPerSecond, long UpBytesPerSecond, int SortRank);

internal sealed class NetworkSampler
{
    private readonly Dictionary<string, (long Received, long Sent, DateTime At)> _last = [];

    public IReadOnlyList<NetworkSample> Sample()
    {
        var now = DateTime.UtcNow;
        var samples = new List<NetworkSample>();

        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces()
                     .Where(n => n.OperationalStatus == OperationalStatus.Up)
                     .Where(n => n.NetworkInterfaceType != NetworkInterfaceType.Loopback))
        {
            var stats = nic.GetIPv4Statistics();
            var key = nic.Id;
            var current = ((long)stats.BytesReceived, (long)stats.BytesSent, now);

            if (_last.TryGetValue(key, out var previous))
            {
                var seconds = Math.Max(0.001, (now - previous.At).TotalSeconds);
                samples.Add(new NetworkSample(
                    key,
                    FormatAdapterName(nic),
                    Math.Max(0, (long)((current.Item1 - previous.Received) / seconds)),
                    Math.Max(0, (long)((current.Item2 - previous.Sent) / seconds)),
                    GetSortRank(nic.NetworkInterfaceType)));
            }

            _last[key] = current;
        }

        return samples
            .OrderBy(s => s.SortRank)
            .ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static string FormatAdapterName(NetworkInterface nic)
    {
        var name = nic.Name.Trim();
        var description = nic.Description.Trim();
        if (string.IsNullOrWhiteSpace(description) ||
            description.Equals(name, StringComparison.OrdinalIgnoreCase) ||
            description.Contains(name, StringComparison.OrdinalIgnoreCase))
        {
            return name;
        }

        return $"{name} / {description}";
    }

    private static int GetSortRank(NetworkInterfaceType type)
    {
        return type switch
        {
            NetworkInterfaceType.Ethernet or
            NetworkInterfaceType.FastEthernetFx or
            NetworkInterfaceType.FastEthernetT or
            NetworkInterfaceType.GigabitEthernet => 0,
            NetworkInterfaceType.Wireless80211 => 1,
            _ => 2
        };
    }
}
