using System.Drawing;
using System.Windows.Controls;
using Hardcodet.Wpf.TaskbarNotification;
using Microsoft.Extensions.DependencyInjection;
using SleepGuard.App.Infrastructure;
using SleepGuard.App.ViewModels;
using SleepGuard.App.Views;
using SleepGuard.Core.Models;
using SleepGuard.Core.Services;
using Application = System.Windows.Application;

namespace SleepGuard.App.Services;

public sealed class TrayController : IDisposable
{
    private readonly IServiceProvider _services;
    private readonly ThemeService _themeService;
    private readonly WpfThemeManager _themeManager;
    private readonly LocalizationService _loc;
    private readonly MainPanel _mainPanel;
    private readonly MainPanelViewModel _panelViewModel;
    private readonly TaskbarIcon _trayIcon;
    private Icon? _currentIcon;
    private bool? _lastLightTaskbar;
    private bool? _lastGuarding;
    private GuardMode? _lastMode;
    private bool? _lastRu;
    private bool _isSettingsOpen;

    public TrayController(
        IServiceProvider services,
        ThemeService themeService,
        WpfThemeManager themeManager,
        LocalizationService loc,
        MainPanel mainPanel,
        MainPanelViewModel panelViewModel)
    {
        _services = services;
        _themeService = themeService;
        _themeManager = themeManager;
        _loc = loc;
        _mainPanel = mainPanel;
        _panelViewModel = panelViewModel;

        _trayIcon = new TaskbarIcon
        {
            ToolTipText = "SleepGuard",
            LeftClickCommand = new RelayCommand(_ => TogglePanel()),
            ContextMenu = BuildContextMenu()
        };

        _panelViewModel.StateUpdated += OnStateUpdated;
        _panelViewModel.OpenSettingsRequested += OnOpenSettingsRequested;
        _themeService.PaletteChanged += OnPaletteChanged;

        _themeManager.AttachWindowHook(_mainPanel);
        UpdateTrayIcon();
    }

    public void ShowPanel()
    {
        if (!_mainPanel.IsVisible)
        {
            _mainPanel.ShowNearTray();
        }
        else
        {
            _mainPanel.Activate();
        }
    }

    private ContextMenu BuildContextMenu()
    {
        var menu = new ContextMenu();

        var autoItem = new MenuItem { Header = _loc.TrayModeAuto };
        autoItem.Click += (_, _) => _panelViewModel.SetMode(GuardMode.Auto);

        var alwaysItem = new MenuItem { Header = _loc.TrayModeAlways };
        alwaysItem.Click += (_, _) => _panelViewModel.SetMode(GuardMode.AlwaysOn);

        var pauseItem = new MenuItem { Header = _loc.TrayModePaused };
        pauseItem.Click += (_, _) => _panelViewModel.SetMode(GuardMode.Paused);

        var boostMenu = new MenuItem { Header = _loc.TrayTimedBoost };
        var boost30 = new MenuItem { Header = _loc.Tray30Min };
        boost30.Click += (_, _) => _panelViewModel.StartTimedBoost(30);
        var boost60 = new MenuItem { Header = _loc.Tray1Hour };
        boost60.Click += (_, _) => _panelViewModel.StartTimedBoost(60);
        var boost120 = new MenuItem { Header = _loc.Tray2Hours };
        boost120.Click += (_, _) => _panelViewModel.StartTimedBoost(120);
        boostMenu.Items.Add(boost30);
        boostMenu.Items.Add(boost60);
        boostMenu.Items.Add(boost120);

        var settingsItem = new MenuItem { Header = _loc.TraySettings };
        settingsItem.Click += (_, _) => OpenSettings();

        var exitItem = new MenuItem { Header = _loc.TrayExit };
        exitItem.Click += (_, _) => Application.Current?.Shutdown();

        menu.Items.Add(autoItem);
        menu.Items.Add(alwaysItem);
        menu.Items.Add(pauseItem);
        menu.Items.Add(boostMenu);
        menu.Items.Add(new Separator());
        menu.Items.Add(settingsItem);
        menu.Items.Add(new Separator());
        menu.Items.Add(exitItem);
        _lastRu = _loc.IsRu;
        return menu;
    }

    private void TogglePanel()
    {
        _mainPanel.ToggleNearTray();
    }

    private void OnOpenSettingsRequested(object? sender, EventArgs e)
    {
        _mainPanel.HidePanel();
        OpenSettings();
    }

    private void OpenSettings()
    {
        if (_isSettingsOpen)
        {
            return;
        }

        _isSettingsOpen = true;
        try
        {
            var window = _services.GetRequiredService<SettingsWindow>();
            window.ShowDialog();
        }
        finally
        {
            _isSettingsOpen = false;
        }
    }

    private void OnPaletteChanged(object? sender, ThemePalette palette)
    {
        UpdateTrayIcon(force: true);
    }

    private void OnStateUpdated(object? sender, EventArgs e)
    {
        if (_lastRu != _loc.IsRu)
        {
            _trayIcon.ContextMenu = BuildContextMenu();
        }

        UpdateTrayIcon();
        var tip = $"SleepGuard · {_panelViewModel.StatusTitle} ({_panelViewModel.StatusReason})";
        _trayIcon.ToolTipText = tip.Length > 120 ? tip[..120] : tip;
    }

    private void UpdateTrayIcon(bool force = false)
    {
        var palette = _themeService.CurrentPalette;
        var isLight = palette.IsSystemLightTheme;
        var guarding = _panelViewModel.IsGuarding;
        var mode = _panelViewModel.Mode;

        if (!force &&
            _currentIcon is not null &&
            _lastLightTaskbar == isLight &&
            _lastGuarding == guarding &&
            _lastMode == mode)
        {
            return;
        }

        _lastLightTaskbar = isLight;
        _lastGuarding = guarding;
        _lastMode = mode;

        var nextIcon = TrayIconGenerator.CreateIcon(guarding, mode, isLight, palette);
        _trayIcon.Icon = nextIcon;
        _currentIcon?.Dispose();
        _currentIcon = nextIcon;
    }

    public void Dispose()
    {
        _panelViewModel.StateUpdated -= OnStateUpdated;
        _panelViewModel.OpenSettingsRequested -= OnOpenSettingsRequested;
        _themeService.PaletteChanged -= OnPaletteChanged;
        _trayIcon.Dispose();
        _currentIcon?.Dispose();
    }
}
