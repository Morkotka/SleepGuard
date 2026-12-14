namespace SleepGuard.Core.Models;

public sealed class AppSettings
{
    public int ConfigVersion { get; set; } = 2;
    public GuardMode Mode { get; set; } = GuardMode.Auto;
    public AppLanguage Language { get; set; } = AppLanguage.En;
    public int CpuThresholdPercent { get; set; } = 20;
    public int GpuThresholdPercent { get; set; } = 25;
    public int DiskThresholdPercent { get; set; } = 30;
    public double NetworkThresholdMbps { get; set; } = 2.0;
    public int SustainSeconds { get; set; } = 60;
    public int CooldownSeconds { get; set; } = 60;
    public int AutoPauseBatteryPercent { get; set; } = 20;
    public bool KeepDisplayOn { get; set; } = true;
    public bool LaunchAtStartup { get; set; }
    public List<string> WhitelistedProcesses { get; set; } = [];
}
