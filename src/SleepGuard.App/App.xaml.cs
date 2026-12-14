using System.IO;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using SleepGuard.App.Services;
using SleepGuard.App.ViewModels;
using SleepGuard.App.Views;
using SleepGuard.Core.Services;

namespace SleepGuard.App;

public partial class App : System.Windows.Application
{
    private const string MutexName = @"Local\SleepGuard_SingleInstance_Mutex";
    private const string ShowEventName = @"Local\SleepGuard_ShowPanel_Event";

    private ServiceProvider? _serviceProvider;
    private Mutex? _instanceMutex;
    private EventWaitHandle? _showEvent;
    private RegisteredWaitHandle? _registeredWait;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += (_, args) =>
        {
            LogCrash(args.Exception);
            args.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
            {
                LogCrash(ex);
            }
        };
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            LogCrash(args.Exception);
            args.SetObserved();
        };

        _instanceMutex = new Mutex(true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            try
            {
                using var existingEvent = EventWaitHandle.OpenExisting(ShowEventName);
                existingEvent.Set();
            }
            catch
            {
            }

            Shutdown();
            return;
        }

        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);

        var services = new ServiceCollection();

        services.AddSingleton<SettingsService>();
        services.AddSingleton<ThemeService>();
        services.AddSingleton<PowerManagerService>();
        services.AddSingleton<SystemMonitorService>();

        services.AddSingleton<LocalizationService>();
        services.AddSingleton<WpfThemeManager>();
        services.AddSingleton<MainPanelViewModel>();
        services.AddSingleton<MainPanel>();
        services.AddSingleton<TrayController>();

        services.AddTransient<SettingsViewModel>();
        services.AddTransient<SettingsWindow>();

        _serviceProvider = services.BuildServiceProvider();
        var tray = _serviceProvider.GetRequiredService<TrayController>();

        _registeredWait = ThreadPool.RegisterWaitForSingleObject(
            _showEvent,
            (_, _) => Dispatcher.InvokeAsync(() => tray.ShowPanel()),
            null,
            -1,
            false);
    }

    private static void LogCrash(Exception ex)
    {
        try
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SleepGuard");
            Directory.CreateDirectory(dir);
            File.AppendAllText(
                Path.Combine(dir, "crash.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}{Environment.NewLine}");
        }
        catch
        {
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _registeredWait?.Unregister(null);
        _showEvent?.Dispose();
        _serviceProvider?.Dispose();
        if (_instanceMutex is not null)
        {
            try
            {
                _instanceMutex.ReleaseMutex();
            }
            catch
            {
            }
            _instanceMutex.Dispose();
        }
        base.OnExit(e);
    }
}
