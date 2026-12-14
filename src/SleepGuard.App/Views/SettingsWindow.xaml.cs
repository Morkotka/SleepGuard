using System.Windows;
using SleepGuard.App.Services;
using SleepGuard.App.ViewModels;

namespace SleepGuard.App.Views;

public partial class SettingsWindow : Window
{
    private readonly WpfThemeManager _themeManager;

    public SettingsWindow(SettingsViewModel viewModel, WpfThemeManager themeManager)
    {
        _themeManager = themeManager;
        InitializeComponent();
        DataContext = viewModel;
        viewModel.RequestClose += (_, _) => Close();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _themeManager.ApplyWindowChrome(this, roundCorners: true);
    }
}
