<p align="center">
  <img src="https://raw.githubusercontent.com/Morkotka/SleepGuard/main/banner.jpg" alt="SleepGuard Banner" width="100%" />
</p>

# SleepGuard

Smart system tray utility for **Windows 10/11 (x64 & ARM64)** and **Linux** that prevents sleep and display-off **only when your PC is actually busy** (video rendering, compiling, large downloads, or whitelisted apps) — using native OS power APIs (`SetThreadExecutionState` / `systemd-inhibit`) instead of mouse-jiggling hacks.

## Features

- **Activity-Based Sleep Lock**: Monitors **CPU**, **GPU**, **Disk**, and **Network** throughput. When load stays above your threshold for the sustain window, SleepGuard prevents sleep and releases automatically after cooldown.
- **Custom Process Whitelist**: Starts clean with no forced defaults — add only the apps you want via the live running-process picker or by typing a process name (e.g., `blender`, `ffmpeg`, `Premiere Pro`).
- **Quick Timed Boost & 3-Mode Control**: Switch between **Auto**, **Always On**, and **Paused**, or trigger a **30m / 1h / 2h Timed Boost** with one click from the flyout panel or tray menu.
- **Live EN / RU Switcher**: Instant language toggle between **English** and **Russian** across the panel, settings, statuses, and tray menu.
- **Laptop Battery Protection**: Automatically pauses sleep blocking when battery drops below your configured percentage (default `20%`).
- **Windows 11 Dark Design**: Compact flyout panel and scroll-free settings window synced with Windows theme and accent color.

## How It Works

1. Samples system load every 2 seconds in the background (`< 0.5–1% CPU`, GPU counters sampled only when needed).
2. If any enabled metric stays above its threshold for the **Sustain** duration (or a whitelisted process is running), SleepGuard calls Windows `SetThreadExecutionState` (`ES_CONTINUOUS | ES_SYSTEM_REQUIRED | ES_DISPLAY_REQUIRED`) or Linux `systemd-inhibit`.
3. Once activity drops and the **Cooldown** timer expires, normal OS sleep and display-off policies resume automatically.

## Quick Install

### Windows 10 / 11 (x64 & ARM64)
- **Ready-to-run**: Download `SleepGuard-win-x64.zip` from [Releases](https://github.com/Morkotka/SleepGuard/releases), extract, and run `SleepGuard.App.exe` (requires [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)).
- **Full Installer** (with Start Menu / Desktop shortcut & startup): Download `Source code (zip)`, extract, and double-click `Install_SleepGuard.bat`.

### Linux (Ubuntu, Debian, Fedora, Arch, Mint)
Extract the archive and run:
```bash
chmod +x install_linux.sh
./install_linux.sh
```

## Support the Project

I'm really glad if you enjoyed using **SleepGuard** and found it helpful! If you'd like to support further development, you can check out my Boosty page:

- Creator page: [boosty.to/messter](https://boosty.to/messter/about)
- Send a tip: [Donate via Boosty](https://boosty.to/messter/donate)

## License

MIT — © 2026 Morkotka
