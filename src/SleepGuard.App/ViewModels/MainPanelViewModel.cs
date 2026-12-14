using System.Windows.Input;
using System.Windows.Threading;
using SleepGuard.App.Infrastructure;
using SleepGuard.App.Services;
using SleepGuard.Core.Models;
using SleepGuard.Core.Services;

namespace SleepGuard.App.ViewModels;

public sealed class MainPanelViewModel : ObservableObject, IDisposable
{
    private readonly SystemMonitorService _monitor;
    private readonly PowerManagerService _powerManager;
    private readonly SettingsService _settingsService;
    private readonly DispatcherTimer _sampleTimer;

    private bool _isSampling;
    private bool _isPanelOpen;
    private double _highLoadSeconds;
    private double _cooldownSeconds;
    private bool _isAutoLoadLocked;
    private long _lastTickMs;
    private long? _awakeStartedMs;
    private long? _timedBoostUntilMs;

    private double _cpuPercent;
    private double _gpuPercent;
    private double _diskPercent;
    private double _networkMbps;
    private bool _isGuarding;
    private string _statusTitle = "Monitoring";
    private string _statusReason = "Initializing...";
    private string _whitelistSummary = "None running";
    private string _awakeDurationText = string.Empty;

    public LocalizationService Loc { get; }

    public ICommand SetModeCommand { get; }
    public ICommand TimedBoostCommand { get; }
    public ICommand OpenSettingsCommand { get; }
    public ICommand ToggleLanguageCommand { get; }

    public event EventHandler? OpenSettingsRequested;
    public event EventHandler? StateUpdated;

    public GuardMode Mode => _settingsService.Current.Mode;
    public bool IsAutoMode => Mode == GuardMode.Auto;
    public bool IsAlwaysOnMode => Mode == GuardMode.AlwaysOn;
    public bool IsPausedMode => Mode == GuardMode.Paused;

    public double CpuPercent
    {
        get => _cpuPercent;
        private set
        {
            if (SetProperty(ref _cpuPercent, value))
            {
                OnPropertyChanged(nameof(CpuValueText));
                OnPropertyChanged(nameof(IsCpuHot));
            }
        }
    }

    public double GpuPercent
    {
        get => _gpuPercent;
        private set
        {
            if (SetProperty(ref _gpuPercent, value))
            {
                OnPropertyChanged(nameof(GpuValueText));
                OnPropertyChanged(nameof(IsGpuHot));
            }
        }
    }

    public double DiskPercent
    {
        get => _diskPercent;
        private set
        {
            if (SetProperty(ref _diskPercent, value))
            {
                OnPropertyChanged(nameof(DiskValueText));
                OnPropertyChanged(nameof(IsDiskHot));
            }
        }
    }

    public double NetworkMbps
    {
        get => _networkMbps;
        private set
        {
            if (SetProperty(ref _networkMbps, value))
            {
                OnPropertyChanged(nameof(NetValueText));
                OnPropertyChanged(nameof(IsNetHot));
            }
        }
    }

    public string CpuValueText => _settingsService.Current.CpuThresholdPercent > 0
        ? $"{CpuPercent:0.0}% / {_settingsService.Current.CpuThresholdPercent}%"
        : $"{CpuPercent:0.0}% ({Loc.OffText})";

    public string GpuValueText => _settingsService.Current.GpuThresholdPercent > 0
        ? $"{GpuPercent:0.0}% / {_settingsService.Current.GpuThresholdPercent}%"
        : $"{GpuPercent:0.0}% ({Loc.OffText})";

    public string DiskValueText => _settingsService.Current.DiskThresholdPercent > 0
        ? $"{DiskPercent:0.0}% / {_settingsService.Current.DiskThresholdPercent}%"
        : $"{DiskPercent:0.0}% ({Loc.OffText})";

    public string NetValueText => _settingsService.Current.NetworkThresholdMbps > 0
        ? $"{NetworkMbps:0.00} / {_settingsService.Current.NetworkThresholdMbps:0.0} MB/s"
        : $"{NetworkMbps:0.00} MB/s ({Loc.OffText})";

    public bool IsCpuHot => _settingsService.Current.CpuThresholdPercent > 0 && CpuPercent >= _settingsService.Current.CpuThresholdPercent;
    public bool IsGpuHot => _settingsService.Current.GpuThresholdPercent > 0 && GpuPercent >= _settingsService.Current.GpuThresholdPercent;
    public bool IsDiskHot => _settingsService.Current.DiskThresholdPercent > 0 && DiskPercent >= _settingsService.Current.DiskThresholdPercent;
    public bool IsNetHot => _settingsService.Current.NetworkThresholdMbps > 0 && NetworkMbps >= _settingsService.Current.NetworkThresholdMbps;

    public bool IsGuarding
    {
        get => _isGuarding;
        private set
        {
            if (SetProperty(ref _isGuarding, value))
            {
                OnPropertyChanged(nameof(StatusGlyph));
            }
        }
    }

    public string StatusGlyph => IsGuarding ? "\uE83D" : (IsPausedMode ? "\uE769" : "\uE708");

    public string StatusTitle
    {
        get => _statusTitle;
        private set => SetProperty(ref _statusTitle, value);
    }

    public string StatusReason
    {
        get => _statusReason;
        private set => SetProperty(ref _statusReason, value);
    }

    public string WhitelistSummary
    {
        get => _whitelistSummary;
        private set => SetProperty(ref _whitelistSummary, value);
    }

    public string AwakeDurationText
    {
        get => _awakeDurationText;
        private set
        {
            if (SetProperty(ref _awakeDurationText, value))
            {
                OnPropertyChanged(nameof(HasAwakeDuration));
            }
        }
    }

    public bool HasAwakeDuration => !string.IsNullOrEmpty(AwakeDurationText);

    public MainPanelViewModel(
        SystemMonitorService monitor,
        PowerManagerService powerManager,
        SettingsService settingsService,
        LocalizationService loc)
    {
        _monitor = monitor;
        _powerManager = powerManager;
        _settingsService = settingsService;
        Loc = loc;
        _lastTickMs = Environment.TickCount64;

        SetModeCommand = new RelayCommand(p =>
        {
            if (p is string s && Enum.TryParse<GuardMode>(s, true, out var nextMode))
            {
                SetMode(nextMode);
            }
        });

        TimedBoostCommand = new RelayCommand(p =>
        {
            if (p is string s && int.TryParse(s, out var mins) && mins > 0)
            {
                StartTimedBoost(mins);
            }
        });

        OpenSettingsCommand = new RelayCommand(_ => OpenSettingsRequested?.Invoke(this, EventArgs.Empty));
        ToggleLanguageCommand = new RelayCommand(_ => ToggleLanguage());

        _settingsService.SettingsChanged += OnSettingsChanged;

        _sampleTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(2)
        };
        _sampleTimer.Tick += async (_, _) => await SampleAndEvaluateAsync();
        _sampleTimer.Start();

        _ = SampleAndEvaluateAsync();
    }

    public void SetPanelOpen(bool isOpen)
    {
        _isPanelOpen = isOpen;
        if (isOpen)
        {
            _ = SampleAndEvaluateAsync();
        }
    }

    public void ToggleLanguage()
    {
        var current = _settingsService.Current;
        current.Language = current.Language == AppLanguage.En ? AppLanguage.Ru : AppLanguage.En;
        _settingsService.Save(current);
    }

    public void SetMode(GuardMode mode)
    {
        _timedBoostUntilMs = null;
        var current = _settingsService.Current;
        if (current.Mode == mode)
        {
            return;
        }

        current.Mode = mode;
        _highLoadSeconds = 0;
        _cooldownSeconds = 0;
        _isAutoLoadLocked = false;
        _settingsService.Save(current);
        NotifyModeProperties();
        _ = SampleAndEvaluateAsync();
    }

    public void StartTimedBoost(int minutes)
    {
        _timedBoostUntilMs = Environment.TickCount64 + minutes * 60_000L;
        var current = _settingsService.Current;
        current.Mode = GuardMode.AlwaysOn;
        _settingsService.Save(current);
        NotifyModeProperties();
        _ = SampleAndEvaluateAsync();
    }

    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        Loc.Refresh();
        NotifyModeProperties();
        OnPropertyChanged(nameof(CpuValueText));
        OnPropertyChanged(nameof(GpuValueText));
        OnPropertyChanged(nameof(DiskValueText));
        OnPropertyChanged(nameof(NetValueText));
        OnPropertyChanged(nameof(IsCpuHot));
        OnPropertyChanged(nameof(IsGpuHot));
        OnPropertyChanged(nameof(IsDiskHot));
        OnPropertyChanged(nameof(IsNetHot));
        _ = SampleAndEvaluateAsync();
    }

    private void NotifyModeProperties()
    {
        OnPropertyChanged(nameof(Mode));
        OnPropertyChanged(nameof(IsAutoMode));
        OnPropertyChanged(nameof(IsAlwaysOnMode));
        OnPropertyChanged(nameof(IsPausedMode));
        OnPropertyChanged(nameof(StatusGlyph));
    }

    private async Task SampleAndEvaluateAsync()
    {
        if (_isSampling)
        {
            return;
        }

        _isSampling = true;
        try
        {
            var settings = _settingsService.Current;
            var whitelistCopy = settings.WhitelistedProcesses.ToList();
            var sampleGpu = settings.GpuThresholdPercent > 0 || _isPanelOpen;

            var snapshot = await Task.Run(() => _monitor.Sample(whitelistCopy, sampleGpu));

            var nowMs = Environment.TickCount64;
            var dtSeconds = Math.Clamp((nowMs - _lastTickMs) / 1000.0, 0.5, 10.0);
            _lastTickMs = nowMs;

            CpuPercent = Math.Round(snapshot.CpuPercent, 1);
            GpuPercent = Math.Round(snapshot.GpuPercent, 1);
            DiskPercent = Math.Round(snapshot.DiskPercent, 1);
            NetworkMbps = Math.Round(snapshot.NetworkMbps, 2);

            WhitelistSummary = snapshot.MatchedWhitelist.Count > 0
                ? string.Join(", ", snapshot.MatchedWhitelist)
                : Loc.NoneRunning;

            bool shouldGuard = EvaluateGuardState(settings, snapshot, dtSeconds, nowMs, out var title, out var reason);

            _powerManager.ApplyState(shouldGuard, settings.KeepDisplayOn);
            IsGuarding = shouldGuard;
            StatusTitle = title;
            StatusReason = reason;

            if (shouldGuard)
            {
                _awakeStartedMs ??= nowMs;
                var span = TimeSpan.FromMilliseconds(nowMs - _awakeStartedMs.Value);
                var prefix = Loc.IsRu ? "Активен" : "Awake";
                AwakeDurationText = span.TotalHours >= 1
                    ? $"{prefix} {(int)span.TotalHours}h {span.Minutes:00}m"
                    : $"{prefix} {span.Minutes}m {span.Seconds:00}s";
            }
            else
            {
                _awakeStartedMs = null;
                AwakeDurationText = string.Empty;
            }

            StateUpdated?.Invoke(this, EventArgs.Empty);
        }
        catch
        {
        }
        finally
        {
            _isSampling = false;
        }
    }

    private bool EvaluateGuardState(
        AppSettings settings,
        SystemSnapshot snapshot,
        double dtSeconds,
        long nowMs,
        out string title,
        out string reason)
    {
        if (settings.Mode == GuardMode.Paused)
        {
            _highLoadSeconds = 0;
            _cooldownSeconds = 0;
            _isAutoLoadLocked = false;
            _timedBoostUntilMs = null;
            title = Loc.FormatStatus("PausedTitle");
            reason = Loc.FormatStatus("PausedReason");
            return false;
        }

        if (settings.Mode == GuardMode.AlwaysOn)
        {
            _highLoadSeconds = 0;
            _cooldownSeconds = 0;
            _isAutoLoadLocked = false;

            if (_timedBoostUntilMs.HasValue)
            {
                var leftMs = _timedBoostUntilMs.Value - nowMs;
                if (leftMs <= 0)
                {
                    _timedBoostUntilMs = null;
                    settings.Mode = GuardMode.Auto;
                    _settingsService.Save(settings);
                    NotifyModeProperties();
                }
                else
                {
                    var left = TimeSpan.FromMilliseconds(leftMs);
                    var formatted = left.TotalHours >= 1
                        ? $"{(int)left.TotalHours}h {left.Minutes:00}m"
                        : $"{left.Minutes}m {left.Seconds:00}s";
                    title = Loc.FormatStatus("BoostTitle");
                    reason = Loc.FormatStatus("BoostReason", formatted);
                    return true;
                }
            }
            else
            {
                title = Loc.FormatStatus("AlwaysOnTitle");
                reason = settings.KeepDisplayOn
                    ? Loc.FormatStatus("AlwaysOnDisplayReason")
                    : Loc.FormatStatus("AlwaysOnSystemReason");
                return true;
            }
        }

        if (settings.AutoPauseBatteryPercent > 0 &&
            snapshot.IsOnBattery &&
            snapshot.BatteryPercent <= settings.AutoPauseBatteryPercent)
        {
            _highLoadSeconds = 0;
            _cooldownSeconds = 0;
            _isAutoLoadLocked = false;
            title = Loc.FormatStatus("BatteryTitle");
            reason = Loc.FormatStatus("BatteryReason", snapshot.BatteryPercent, settings.AutoPauseBatteryPercent);
            return false;
        }

        if (snapshot.MatchedWhitelist.Count > 0)
        {
            _cooldownSeconds = 0;
            title = Loc.FormatStatus("WhitelistTitle");
            reason = Loc.FormatStatus("WhitelistReason", string.Join(", ", snapshot.MatchedWhitelist.Take(2)));
            return true;
        }

        var triggerReason = FindTriggeredMetric(settings, snapshot);
        if (triggerReason is not null)
        {
            _cooldownSeconds = 0;
            _highLoadSeconds += dtSeconds;

            if (_highLoadSeconds >= Math.Max(0, settings.SustainSeconds) || _isAutoLoadLocked)
            {
                _isAutoLoadLocked = true;
                title = Loc.FormatStatus("HeavyLoadTitle");
                reason = triggerReason;
                return true;
            }

            var remaining = Math.Max(1, (int)Math.Ceiling(settings.SustainSeconds - _highLoadSeconds));
            title = Loc.FormatStatus("MonitoringTitle");
            reason = Loc.FormatStatus("LockingInReason", triggerReason, remaining);
            return false;
        }

        _highLoadSeconds = 0;
        if (_isAutoLoadLocked)
        {
            _cooldownSeconds += dtSeconds;
            if (_cooldownSeconds < Math.Max(0, settings.CooldownSeconds))
            {
                var left = Math.Max(1, (int)Math.Ceiling(settings.CooldownSeconds - _cooldownSeconds));
                title = Loc.FormatStatus("CooldownTitle");
                reason = Loc.FormatStatus("CooldownReason", left);
                return true;
            }

            _isAutoLoadLocked = false;
            _cooldownSeconds = 0;
        }

        title = Loc.FormatStatus("IdleTitle");
        reason = snapshot.IsOnBattery
            ? Loc.FormatStatus("IdleBatteryReason", snapshot.BatteryPercent)
            : Loc.FormatStatus("IdleNormalReason");
        return false;
    }

    private static string? FindTriggeredMetric(AppSettings settings, SystemSnapshot snapshot)
    {
        if (settings.CpuThresholdPercent > 0 && snapshot.CpuPercent >= settings.CpuThresholdPercent)
        {
            return $"CPU {snapshot.CpuPercent:0}% (>= {settings.CpuThresholdPercent}%)";
        }

        if (settings.GpuThresholdPercent > 0 && snapshot.GpuPercent >= settings.GpuThresholdPercent)
        {
            return $"GPU {snapshot.GpuPercent:0}% (>= {settings.GpuThresholdPercent}%)";
        }

        if (settings.DiskThresholdPercent > 0 && snapshot.DiskPercent >= settings.DiskThresholdPercent)
        {
            return $"Disk {snapshot.DiskPercent:0}% (>= {settings.DiskThresholdPercent}%)";
        }

        if (settings.NetworkThresholdMbps > 0 && snapshot.NetworkMbps >= settings.NetworkThresholdMbps)
        {
            return $"Net {snapshot.NetworkMbps:0.0} MB/s (>= {settings.NetworkThresholdMbps:0.0})";
        }

        return null;
    }

    public void Dispose()
    {
        _sampleTimer.Stop();
        _settingsService.SettingsChanged -= OnSettingsChanged;
    }
}
