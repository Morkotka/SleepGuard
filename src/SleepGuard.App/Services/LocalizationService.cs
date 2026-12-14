using SleepGuard.App.Infrastructure;
using SleepGuard.Core.Models;
using SleepGuard.Core.Services;

namespace SleepGuard.App.Services;

public sealed class LocalizationService : ObservableObject
{
    private readonly SettingsService _settingsService;

    public bool IsRu => _settingsService.Current.Language == AppLanguage.Ru;
    public string LanguageBadge => IsRu ? "RU" : "EN";

    public string ModeAuto => IsRu ? "Авто" : "Auto";
    public string ModeAlwaysOn => IsRu ? "Всегда" : "Always On";
    public string ModePaused => IsRu ? "Пауза" : "Paused";
    public string QuickBoostLabel => IsRu ? "Таймер:" : "Boost:";
    public string Boost30m => IsRu ? "30м" : "30m";
    public string Boost1h => IsRu ? "1ч" : "1h";
    public string Boost2h => IsRu ? "2ч" : "2h";
    public string OffText => IsRu ? "выкл" : "off";

    public string CpuLabel => "CPU";
    public string GpuLabel => "GPU";
    public string DiskLabel => IsRu ? "Диск" : "Disk";
    public string NetworkLabel => IsRu ? "Сеть" : "Network";
    public string WhitelistLabel => IsRu ? "Белый список" : "Whitelist";
    public string NoneRunning => IsRu ? "Нет активных" : "None running";
    public string SettingsTooltip => IsRu ? "Настройки" : "Settings";
    public string LanguageTooltip => IsRu ? "Сменить язык (RU / EN)" : "Switch language (EN / RU)";

    public string SettingsWindowTitle => IsRu ? "SleepGuard — Настройки" : "SleepGuard — Settings";
    public string SettingsHeader => IsRu ? "Настройки SleepGuard" : "SleepGuard Settings";
    public string SectionTriggers => IsRu ? "Пороги срабатывания" : "Activity Triggers";
    public string SectionBehavior => IsRu ? "Поведение" : "Behavior";
    public string CpuThresholdLabel => IsRu ? "CPU (%) · 0 = выкл" : "CPU (%) · 0 = off";
    public string GpuThresholdLabel => IsRu ? "GPU (%) · 0 = выкл" : "GPU (%) · 0 = off";
    public string DiskThresholdLabel => IsRu ? "Диск (%) · 0 = выкл" : "Disk (%) · 0 = off";
    public string NetThresholdLabel => IsRu ? "Сеть (МБ/с) · 0 = выкл" : "Net (MB/s) · 0 = off";
    public string SustainLabel => IsRu ? "Удержание (сек)" : "Sustain (sec)";
    public string CooldownLabel => IsRu ? "Остывание (сек)" : "Cooldown (sec)";
    public string BatteryLabel => IsRu ? "Пауза при заряде батареи ниже (%) · 0 = выкл" : "Auto-pause on battery below (%) · 0 = off";
    public string KeepDisplayLabel => IsRu ? "Не выключать экран" : "Keep display awake";
    public string StartupLabel => IsRu ? "Запуск с Windows" : "Launch at startup";
    public string WhitelistHeader => IsRu ? "Белый список приложений" : "Process Whitelist";
    public string PickRunningHint => IsRu ? "Выбрать из запущенных программ..." : "Pick from running apps...";
    public string AddButton => IsRu ? "Добавить" : "Add";
    public string ClearButton => IsRu ? "Очистить" : "Clear";
    public string SaveButton => IsRu ? "Сохранить" : "Save";

    public string TrayModeAuto => IsRu ? "Режим: Авто" : "Mode: Auto";
    public string TrayModeAlways => IsRu ? "Режим: Всегда включён" : "Mode: Always On";
    public string TrayModePaused => IsRu ? "Режим: Пауза" : "Mode: Paused";
    public string TrayTimedBoost => IsRu ? "Таймер активности" : "Timed Boost";
    public string Tray30Min => IsRu ? "30 минут" : "30 minutes";
    public string Tray1Hour => IsRu ? "1 час" : "1 hour";
    public string Tray2Hours => IsRu ? "2 часа" : "2 hours";
    public string TraySettings => IsRu ? "Настройки" : "Settings";
    public string TrayExit => IsRu ? "Выход" : "Exit";

    public LocalizationService(SettingsService settingsService)
    {
        _settingsService = settingsService;
    }

    public void Refresh()
    {
        OnPropertyChanged(string.Empty);
    }

    public string FormatStatus(string key, params object[] args) => (key, IsRu) switch
    {
        ("PausedTitle", true) => "Пауза",
        ("PausedTitle", false) => "Paused",
        ("PausedReason", true) => "Защита от сна приостановлена",
        ("PausedReason", false) => "Sleep protection is paused",
        ("AlwaysOnTitle", true) => "Активен (Всегда)",
        ("AlwaysOnTitle", false) => "Awake (Always On)",
        ("AlwaysOnDisplayReason", true) => "Ручной режим · ПК и экран не спят",
        ("AlwaysOnDisplayReason", false) => "Manual lock · System & display awake",
        ("AlwaysOnSystemReason", true) => "Ручной режим · ПК не спит",
        ("AlwaysOnSystemReason", false) => "Manual lock · System awake",
        ("BoostTitle", true) => "Активен (Таймер)",
        ("BoostTitle", false) => "Awake (Timed Boost)",
        ("BoostReason", true) => $"Осталось: {args[0]}",
        ("BoostReason", false) => $"Remaining: {args[0]}",
        ("BatteryTitle", true) => "Пауза (Батарея)",
        ("BatteryTitle", false) => "Paused (Low Battery)",
        ("BatteryReason", true) => $"Заряд {args[0]}% (<= {args[1]}%)",
        ("BatteryReason", false) => $"Battery at {args[0]}% (<= {args[1]}%)",
        ("WhitelistTitle", true) => "Активен (Белый список)",
        ("WhitelistTitle", false) => "Awake (Whitelist)",
        ("WhitelistReason", true) => $"Запущено: {args[0]}",
        ("WhitelistReason", false) => $"Running: {args[0]}",
        ("HeavyLoadTitle", true) => "Активен (Нагрузка)",
        ("HeavyLoadTitle", false) => "Awake (Heavy Load)",
        ("MonitoringTitle", true) => "Мониторинг",
        ("MonitoringTitle", false) => "Monitoring",
        ("LockingInReason", true) => $"{args[0]} · блок через {args[1]}с",
        ("LockingInReason", false) => $"{args[0]} · locking in {args[1]}s",
        ("CooldownTitle", true) => "Активен (Остывание)",
        ("CooldownTitle", false) => "Awake (Cooldown)",
        ("CooldownReason", true) => $"Нагрузка спала · сброс через {args[0]}с",
        ("CooldownReason", false) => $"Load dropped · releasing in {args[0]}s",
        ("IdleTitle", true) => "Ожидание",
        ("IdleTitle", false) => "Idle",
        ("IdleBatteryReason", true) => $"От батареи ({args[0]}%) · сон разрешён",
        ("IdleBatteryReason", false) => $"On battery ({args[0]}%) · sleep allowed",
        ("IdleNormalReason", true) => "Нагрузка в норме · сон разрешён",
        ("IdleNormalReason", false) => "System load normal · sleep allowed",
        _ => string.Empty
    };
}
