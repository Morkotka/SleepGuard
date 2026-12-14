namespace SleepGuard.Core.Models;

public readonly record struct ThemePalette(
    bool IsLightTheme,
    bool IsSystemLightTheme,
    byte AccentR,
    byte AccentG,
    byte AccentB);
