using System.Runtime.InteropServices;
using Microsoft.Win32;
using SleepGuard.Core.Models;

namespace SleepGuard.Core.Services;

public sealed class ThemeService
{
    private const string PersonalizePath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmGetColorizationColor(
        out uint colorization,
        [MarshalAs(UnmanagedType.Bool)] out bool opaqueBlend);

    public event EventHandler<ThemePalette>? PaletteChanged;

    public ThemePalette CurrentPalette { get; private set; }

    public ThemeService()
    {
        CurrentPalette = ReadSystemPalette();
    }

    public void Refresh()
    {
        var next = ReadSystemPalette();
        if (next == CurrentPalette)
        {
            return;
        }

        CurrentPalette = next;
        PaletteChanged?.Invoke(this, CurrentPalette);
    }

    private static ThemePalette ReadSystemPalette()
    {
        var (appsLight, systemLight) = ReadThemeFlags();
        var (r, g, b) = ReadDwmAccent();

        return new ThemePalette
        {
            IsLightTheme = appsLight,
            IsSystemLightTheme = systemLight,
            AccentR = r,
            AccentG = g,
            AccentB = b
        };
    }

    private static (bool AppsLight, bool SystemLight) ReadThemeFlags()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(PersonalizePath);
            var apps = key?.GetValue("AppsUseLightTheme") is int a && a != 0;
            var sys = key?.GetValue("SystemUsesLightTheme") is int s && s != 0;
            return (apps, sys);
        }
        catch
        {
            return (false, false);
        }
    }

    private static (byte R, byte G, byte B) ReadDwmAccent()
    {
        try
        {
            if (DwmGetColorizationColor(out var argb, out _) == 0)
            {
                return (
                    (byte)((argb >> 16) & 0xFF),
                    (byte)((argb >> 8) & 0xFF),
                    (byte)(argb & 0xFF)
                );
            }
        }
        catch
        {
        }

        return (0x00, 0x78, 0xD4);
    }
}
