using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using SleepGuard.App.ViewModels;
using Size = System.Windows.Size;

namespace SleepGuard.App.Views;

public partial class MainPanel : Window
{
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwcpRound = 2;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private long _lastDeactivatedTicks;

    public MainPanel(MainPanelViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Deactivated += (_, _) =>
        {
            _lastDeactivatedTicks = Environment.TickCount64;
            HidePanel();
        };
        SizeChanged += (_, _) =>
        {
            if (IsVisible)
            {
                PositionNearTray();
            }
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                int preference = DwmwcpRound;
                DwmSetWindowAttribute(hwnd, DwmwaWindowCornerPreference, ref preference, sizeof(int));
            }
        }
        catch
        {
        }
    }

    public void ToggleNearTray()
    {
        if (IsVisible)
        {
            HidePanel();
            return;
        }

        if (Environment.TickCount64 - _lastDeactivatedTicks < 220)
        {
            return;
        }

        ShowNearTray();
    }

    public void ShowNearTray()
    {
        Measure(new Size(Width, MaxHeight));
        PositionNearTray();
        Show();
        Activate();

        if (DataContext is MainPanelViewModel vm)
        {
            vm.SetPanelOpen(true);
        }
    }

    public void HidePanel()
    {
        if (IsVisible)
        {
            Hide();
        }

        if (DataContext is MainPanelViewModel vm)
        {
            vm.SetPanelOpen(false);
        }
    }

    private void PositionNearTray()
    {
        var workArea = SystemParameters.WorkArea;
        var panelHeight = ActualHeight > 0 ? ActualHeight : DesiredSize.Height;
        Left = workArea.Right - Width - 12;
        Top = Math.Max(workArea.Top + 12, workArea.Bottom - panelHeight - 12);
    }
}
