using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using SleepGuard.Core.Models;

namespace SleepGuard.Core.Services;

public sealed class SystemMonitorService : IDisposable
{
    private static readonly HashSet<string> IgnoredSystemProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Idle", "System", "Registry", "smss", "csrss", "wininit", "services", "lsass",
        "svchost", "fontdrvhost", "dwm", "conhost", "sihost", "taskhostw", "ctfmon",
        "RuntimeBroker", "dllhost", "WmiPrvSE", "spoolsv", "SearchIndexer", "SearchHost",
        "StartMenuExperienceHost", "ShellExperienceHost", "TextInputHost", "audiodg",
        "Memory Compression", "AggregatorHost", "SecurityHealthService", "MsMpEng",
        "NisSrv", "dasHost", "backgroundTaskHost", "SystemSettings"
    };

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime
    {
        public uint LowDateTime;
        public uint HighDateTime;

        public ulong ToUInt64() => ((ulong)HighDateTime << 32) | LowDateTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemPowerStatus
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out FileTime idleTime, out FileTime kernelTime, out FileTime userTime);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemPowerStatus(out SystemPowerStatus lpSystemPowerStatus);

    private ulong _prevIdle;
    private ulong _prevKernel;
    private ulong _prevUser;
    private bool _hasCpuBaseline;

    private long _prevNetBytes;
    private long _prevNetTicks;
    private bool _hasNetBaseline;

    private PerformanceCounter? _diskCounter;
    private bool _diskCounterFailed;

    private readonly List<PerformanceCounter> _gpuCounters = [];
    private long _lastGpuRefreshTicks;
    private bool _gpuCounterFailed;

    public SystemSnapshot Sample(IReadOnlyList<string> whitelist, bool sampleGpu)
    {
        var cpu = ReadCpuPercent();
        var disk = ReadDiskPercent();
        var gpu = sampleGpu ? ReadGpuPercent() : 0.0;
        var netMbps = ReadNetworkMbps();
        var (onBattery, batteryPct) = ReadBatteryStatus();
        var matched = MatchWhitelist(whitelist);

        return new SystemSnapshot
        {
            CpuPercent = cpu,
            GpuPercent = gpu,
            DiskPercent = disk,
            NetworkMbps = netMbps,
            IsOnBattery = onBattery,
            BatteryPercent = batteryPct,
            MatchedWhitelist = matched
        };
    }

    public static IReadOnlyList<string> GetRunningAppNames()
    {
        var windowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var others = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        Process[] processes;
        try
        {
            processes = Process.GetProcesses();
        }
        catch
        {
            return [];
        }

        foreach (var proc in processes)
        {
            using (proc)
            {
                try
                {
                    var name = proc.ProcessName;
                    if (string.IsNullOrWhiteSpace(name) || IgnoredSystemProcesses.Contains(name))
                    {
                        continue;
                    }

                    if (proc.MainWindowHandle != IntPtr.Zero)
                    {
                        windowed.Add(name);
                    }
                    else
                    {
                        others.Add(name);
                    }
                }
                catch
                {
                }
            }
        }

        var result = windowed.OrderBy(s => s, StringComparer.OrdinalIgnoreCase).ToList();
        foreach (var name in others.OrderBy(s => s, StringComparer.OrdinalIgnoreCase))
        {
            if (!windowed.Contains(name))
            {
                result.Add(name);
            }
        }

        return result;
    }

    private static (bool OnBattery, int Percent) ReadBatteryStatus()
    {
        try
        {
            if (GetSystemPowerStatus(out var status))
            {
                bool hasBattery = (status.BatteryFlag & 128) == 0 && status.BatteryLifePercent <= 100;
                bool onBattery = hasBattery && status.ACLineStatus == 0;
                int pct = status.BatteryLifePercent <= 100 ? status.BatteryLifePercent : 100;
                return (onBattery, pct);
            }
        }
        catch
        {
        }

        return (false, 100);
    }

    private double ReadCpuPercent()
    {
        try
        {
            if (!GetSystemTimes(out var idleFt, out var kernelFt, out var userFt))
            {
                return 0;
            }

            var idle = idleFt.ToUInt64();
            var kernel = kernelFt.ToUInt64();
            var user = userFt.ToUInt64();

            if (!_hasCpuBaseline)
            {
                _prevIdle = idle;
                _prevKernel = kernel;
                _prevUser = user;
                _hasCpuBaseline = true;
                return 0;
            }

            var idleDiff = idle - _prevIdle;
            var kernelDiff = kernel - _prevKernel;
            var userDiff = user - _prevUser;

            _prevIdle = idle;
            _prevKernel = kernel;
            _prevUser = user;

            var total = kernelDiff + userDiff;
            if (total == 0)
            {
                return 0;
            }

            var busy = total - idleDiff;
            return Math.Clamp((double)busy / total * 100.0, 0.0, 100.0);
        }
        catch
        {
            return 0;
        }
    }

    private double ReadDiskPercent()
    {
        if (_diskCounterFailed)
        {
            return 0;
        }

        try
        {
            if (_diskCounter is null)
            {
                _diskCounter = new PerformanceCounter("PhysicalDisk", "% Disk Time", "_Total");
                _ = _diskCounter.NextValue();
                return 0;
            }

            return Math.Clamp(_diskCounter.NextValue(), 0.0, 100.0);
        }
        catch
        {
            _diskCounterFailed = true;
            _diskCounter?.Dispose();
            _diskCounter = null;
            return 0;
        }
    }

    private double ReadGpuPercent()
    {
        if (_gpuCounterFailed)
        {
            return 0;
        }

        try
        {
            var now = Environment.TickCount64;
            if (_gpuCounters.Count == 0 || now - _lastGpuRefreshTicks > 30000)
            {
                RefreshGpuCounters();
                _lastGpuRefreshTicks = now;
                return 0;
            }

            double sum = 0;
            foreach (var counter in _gpuCounters)
            {
                try
                {
                    sum += counter.NextValue();
                }
                catch
                {
                }
            }

            return Math.Clamp(sum, 0.0, 100.0);
        }
        catch
        {
            _gpuCounterFailed = true;
            ClearGpuCounters();
            return 0;
        }
    }

    private void RefreshGpuCounters()
    {
        ClearGpuCounters();
        if (!PerformanceCounterCategory.Exists("GPU Engine"))
        {
            _gpuCounterFailed = true;
            return;
        }

        var category = new PerformanceCounterCategory("GPU Engine");
        var instances = category.GetInstanceNames();
        foreach (var instance in instances)
        {
            if (instance.Contains("engtype_3D", StringComparison.OrdinalIgnoreCase) ||
                instance.Contains("engtype_VideoEncode", StringComparison.OrdinalIgnoreCase))
            {
                var counter = new PerformanceCounter("GPU Engine", "Utilization Percentage", instance);
                _ = counter.NextValue();
                _gpuCounters.Add(counter);
                if (_gpuCounters.Count >= 24)
                {
                    break;
                }
            }
        }
    }

    private void ClearGpuCounters()
    {
        foreach (var c in _gpuCounters)
        {
            c.Dispose();
        }
        _gpuCounters.Clear();
    }

    private double ReadNetworkMbps()
    {
        try
        {
            long totalBytes = 0;
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up ||
                    ni.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                {
                    continue;
                }

                var stats = ni.GetIPStatistics();
                totalBytes += stats.BytesReceived + stats.BytesSent;
            }

            var nowTicks = Environment.TickCount64;
            if (!_hasNetBaseline)
            {
                _prevNetBytes = totalBytes;
                _prevNetTicks = nowTicks;
                _hasNetBaseline = true;
                return 0;
            }

            var elapsedSec = (nowTicks - _prevNetTicks) / 1000.0;
            var diffBytes = Math.Max(0, totalBytes - _prevNetBytes);

            _prevNetBytes = totalBytes;
            _prevNetTicks = nowTicks;

            if (elapsedSec <= 0.05)
            {
                return 0;
            }

            return Math.Round(diffBytes / elapsedSec / (1024.0 * 1024.0), 2);
        }
        catch
        {
            return 0;
        }
    }

    private static IReadOnlyList<string> MatchWhitelist(IReadOnlyList<string> whitelist)
    {
        if (whitelist.Count == 0)
        {
            return [];
        }

        var normalizedWhitelist = whitelist
            .Select(NormalizeProcessName)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (normalizedWhitelist.Count == 0)
        {
            return [];
        }

        var matched = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        Process[] processes;
        try
        {
            processes = Process.GetProcesses();
        }
        catch
        {
            return [];
        }

        foreach (var proc in processes)
        {
            using (proc)
            {
                try
                {
                    var name = proc.ProcessName;
                    if (string.IsNullOrWhiteSpace(name))
                    {
                        continue;
                    }

                    foreach (var target in normalizedWhitelist)
                    {
                        if (string.Equals(name, target, StringComparison.OrdinalIgnoreCase))
                        {
                            matched.Add(name);
                        }
                    }
                }
                catch
                {
                }
            }
        }

        return matched.OrderBy(s => s, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static string NormalizeProcessName(string raw)
    {
        var trimmed = raw.Trim();
        if (trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[..^4];
        }
        return trimmed;
    }

    public void Dispose()
    {
        _diskCounter?.Dispose();
        ClearGpuCounters();
    }
}
