using System.Collections.ObjectModel;
using System.Windows.Input;
using SleepGuard.App.Infrastructure;
using SleepGuard.App.Services;
using SleepGuard.Core.Models;
using SleepGuard.Core.Services;
using Application = System.Windows.Application;

namespace SleepGuard.App.ViewModels;

public sealed class SettingsViewModel : ObservableObject
{
    private readonly SettingsService _settingsService;

    private int _cpuThresholdPercent;
    private int _gpuThresholdPercent;
    private int _diskThresholdPercent;
    private double _networkThresholdMbps;
    private int _sustainSeconds;
    private int _cooldownSeconds;
    private int _autoPauseBatteryPercent;
    private bool _keepDisplayOn;
    private bool _launchAtStartup;
    private bool _isRuLanguage;
    private string _newProcessName = string.Empty;
    private string? _selectedRunningProcess;

    public LocalizationService Loc { get; }
    public ObservableCollection<string> WhitelistedProcesses { get; } = [];
    public ObservableCollection<string> RunningProcesses { get; } = [];

    public bool IsRuLanguage
    {
        get => _isRuLanguage;
        set
        {
            if (SetProperty(ref _isRuLanguage, value))
            {
                OnPropertyChanged(nameof(IsEnLanguage));
                _settingsService.Current.Language = value ? AppLanguage.Ru : AppLanguage.En;
                Loc.Refresh();
            }
        }
    }

    public bool IsEnLanguage
    {
        get => !IsRuLanguage;
        set
        {
            if (value)
            {
                IsRuLanguage = false;
            }
        }
    }

    public int CpuThresholdPercent
    {
        get => _cpuThresholdPercent;
        set => SetProperty(ref _cpuThresholdPercent, Math.Clamp(value, 0, 100));
    }

    public int GpuThresholdPercent
    {
        get => _gpuThresholdPercent;
        set => SetProperty(ref _gpuThresholdPercent, Math.Clamp(value, 0, 100));
    }

    public int DiskThresholdPercent
    {
        get => _diskThresholdPercent;
        set => SetProperty(ref _diskThresholdPercent, Math.Clamp(value, 0, 100));
    }

    public double NetworkThresholdMbps
    {
        get => _networkThresholdMbps;
        set => SetProperty(ref _networkThresholdMbps, Math.Clamp(value, 0, 1000));
    }

    public int SustainSeconds
    {
        get => _sustainSeconds;
        set => SetProperty(ref _sustainSeconds, Math.Clamp(value, 0, 3600));
    }

    public int CooldownSeconds
    {
        get => _cooldownSeconds;
        set => SetProperty(ref _cooldownSeconds, Math.Clamp(value, 0, 3600));
    }

    public int AutoPauseBatteryPercent
    {
        get => _autoPauseBatteryPercent;
        set => SetProperty(ref _autoPauseBatteryPercent, Math.Clamp(value, 0, 99));
    }

    public bool KeepDisplayOn
    {
        get => _keepDisplayOn;
        set => SetProperty(ref _keepDisplayOn, value);
    }

    public bool LaunchAtStartup
    {
        get => _launchAtStartup;
        set => SetProperty(ref _launchAtStartup, value);
    }

    public string NewProcessName
    {
        get => _newProcessName;
        set => SetProperty(ref _newProcessName, value);
    }

    public string? SelectedRunningProcess
    {
        get => _selectedRunningProcess;
        set
        {
            if (SetProperty(ref _selectedRunningProcess, value) && !string.IsNullOrWhiteSpace(value))
            {
                AddProcessByName(value);
                _selectedRunningProcess = null;
                OnPropertyChanged(nameof(SelectedRunningProcess));
            }
        }
    }

    public ICommand AddProcessCommand { get; }
    public ICommand RemoveProcessCommand { get; }
    public ICommand ClearWhitelistCommand { get; }
    public ICommand SaveCommand { get; }

    public event EventHandler? RequestClose;

    public SettingsViewModel(SettingsService settingsService, LocalizationService loc)
    {
        _settingsService = settingsService;
        Loc = loc;

        var current = settingsService.Current;
        _isRuLanguage = current.Language == AppLanguage.Ru;
        _cpuThresholdPercent = current.CpuThresholdPercent;
        _gpuThresholdPercent = current.GpuThresholdPercent;
        _diskThresholdPercent = current.DiskThresholdPercent;
        _networkThresholdMbps = current.NetworkThresholdMbps;
        _sustainSeconds = current.SustainSeconds;
        _cooldownSeconds = current.CooldownSeconds;
        _autoPauseBatteryPercent = current.AutoPauseBatteryPercent;
        _keepDisplayOn = current.KeepDisplayOn;
        _launchAtStartup = current.LaunchAtStartup;

        foreach (var proc in current.WhitelistedProcesses)
        {
            WhitelistedProcesses.Add(proc);
        }

        AddProcessCommand = new RelayCommand(_ => AddProcess());
        RemoveProcessCommand = new RelayCommand(p =>
        {
            if (p is string name)
            {
                WhitelistedProcesses.Remove(name);
            }
        });
        ClearWhitelistCommand = new RelayCommand(_ => WhitelistedProcesses.Clear());
        SaveCommand = new RelayCommand(_ => Save());

        _ = LoadRunningProcessesAsync();
    }

    private async Task LoadRunningProcessesAsync()
    {
        try
        {
            var names = await Task.Run(SystemMonitorService.GetRunningAppNames);
            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                RunningProcesses.Clear();
                foreach (var name in names)
                {
                    RunningProcesses.Add(name);
                }
            });
        }
        catch
        {
        }
    }

    private void AddProcess()
    {
        AddProcessByName(NewProcessName);
        NewProcessName = string.Empty;
    }

    private void AddProcessByName(string raw)
    {
        var normalized = SystemMonitorService.NormalizeProcessName(raw);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return;
        }

        if (!WhitelistedProcesses.Contains(normalized, StringComparer.OrdinalIgnoreCase))
        {
            WhitelistedProcesses.Add(normalized);
        }
    }

    private void Save()
    {
        _settingsService.Save(new AppSettings
        {
            Mode = _settingsService.Current.Mode,
            Language = IsRuLanguage ? AppLanguage.Ru : AppLanguage.En,
            CpuThresholdPercent = CpuThresholdPercent,
            GpuThresholdPercent = GpuThresholdPercent,
            DiskThresholdPercent = DiskThresholdPercent,
            NetworkThresholdMbps = NetworkThresholdMbps,
            SustainSeconds = SustainSeconds,
            CooldownSeconds = CooldownSeconds,
            AutoPauseBatteryPercent = AutoPauseBatteryPercent,
            KeepDisplayOn = KeepDisplayOn,
            LaunchAtStartup = LaunchAtStartup,
            WhitelistedProcesses = WhitelistedProcesses.ToList()
        });

        RequestClose?.Invoke(this, EventArgs.Empty);
    }
}
