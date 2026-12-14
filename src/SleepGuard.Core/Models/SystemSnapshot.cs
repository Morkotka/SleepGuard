namespace SleepGuard.Core.Models;

public sealed record SystemSnapshot
{
    public double CpuPercent { get; init; }
    public double GpuPercent { get; init; }
    public double DiskPercent { get; init; }
    public double NetworkMbps { get; init; }
    public bool IsOnBattery { get; init; }
    public int BatteryPercent { get; init; } = 100;
    public IReadOnlyList<string> MatchedWhitelist { get; init; } = [];
    public IReadOnlyList<string> RunningProcessNames { get; init; } = [];
}
