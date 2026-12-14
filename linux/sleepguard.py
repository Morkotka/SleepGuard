#!/usr/bin/env python3
import json
import os
import signal
import subprocess
import time
import gi

gi.require_version("Gtk", "3.0")
from gi.repository import GLib, Gtk

try:
    gi.require_version("AyatanaAppIndicator3", "0.1")
    from gi.repository import AyatanaAppIndicator3 as AppIndicator3
except ValueError:
    try:
        gi.require_version("AppIndicator3", "0.1")
        from gi.repository import AppIndicator3
    except ValueError:
        AppIndicator3 = None


CONFIG_DIR = os.path.expanduser("~/.config/sleepguard")
CONFIG_PATH = os.path.join(CONFIG_DIR, "settings.json")
ICON_PATH = os.path.join(os.path.dirname(os.path.abspath(__file__)), "icon.png")

DEFAULT_SETTINGS = {
    "mode": "auto",
    "cpu_threshold": 20,
    "network_threshold_mbps": 2.0,
    "sustain_seconds": 60,
    "cooldown_seconds": 60,
    "keep_display_on": True,
    "whitelist": ["ffmpeg", "blender", "handbrake", "python3"],
}


def load_settings():
    os.makedirs(CONFIG_DIR, exist_ok=True)
    if os.path.exists(CONFIG_PATH):
        try:
            with open(CONFIG_PATH, "r", encoding="utf-8") as f:
                data = json.load(f)
                merged = dict(DEFAULT_SETTINGS)
                merged.update(data)
                return merged
        except Exception:
            pass
    return dict(DEFAULT_SETTINGS)


def save_settings(settings):
    os.makedirs(CONFIG_DIR, exist_ok=True)
    with open(CONFIG_PATH, "w", encoding="utf-8") as f:
        json.dump(settings, f, indent=2)


class LinuxMonitor:
    def __init__(self):
        self.prev_cpu = None
        self.prev_net = None
        self.prev_net_time = None

    def read_cpu_percent(self):
        try:
            with open("/proc/stat", "r", encoding="utf-8") as f:
                parts = f.readline().split()[1:]
            vals = [int(x) for x in parts[:8]]
            idle = vals[3] + (vals[4] if len(vals) > 4 else 0)
            total = sum(vals)
            if self.prev_cpu is None:
                self.prev_cpu = (idle, total)
                return 0.0
            prev_idle, prev_total = self.prev_cpu
            self.prev_cpu = (idle, total)
            dt_total = total - prev_total
            dt_idle = idle - prev_idle
            if dt_total <= 0:
                return 0.0
            return max(0.0, min(100.0, (dt_total - dt_idle) / dt_total * 100.0))
        except Exception:
            return 0.0

    def read_network_mbps(self):
        try:
            total_bytes = 0
            with open("/proc/net/dev", "r", encoding="utf-8") as f:
                for line in f.readlines()[2:]:
                    if ":" not in line:
                        continue
                    iface, data = line.split(":", 1)
                    if iface.strip() == "lo":
                        continue
                    cols = data.split()
                    if len(cols) >= 9:
                        total_bytes += int(cols[0]) + int(cols[8])
            now = time.monotonic()
            if self.prev_net is None:
                self.prev_net = total_bytes
                self.prev_net_time = now
                return 0.0
            elapsed = now - self.prev_net_time
            diff = max(0, total_bytes - self.prev_net)
            self.prev_net = total_bytes
            self.prev_net_time = now
            if elapsed <= 0.05:
                return 0.0
            return diff / elapsed / (1024.0 * 1024.0)
        except Exception:
            return 0.0

    @staticmethod
    def find_whitelisted(whitelist):
        if not whitelist:
            return []
        targets = {w.strip().lower() for w in whitelist if w.strip()}
        try:
            out = subprocess.check_output(["ps", "-eo", "comm="], text=True)
            running = {line.strip().lower() for line in out.splitlines() if line.strip()}
            return sorted(targets & running)
        except Exception:
            return []


class SleepGuardTray:
    def __init__(self):
        self.settings = load_settings()
        self.monitor = LinuxMonitor()
        self.inhibit_proc = None
        self.high_load_sec = 0.0
        self.cooldown_sec = 0.0
        self.auto_locked = False
        self.boost_until = None
        self.last_tick = time.monotonic()

        self.status_label = "Idle"

        if AppIndicator3 is not None:
            icon_name = ICON_PATH if os.path.exists(ICON_PATH) else "security-high"
            self.indicator = AppIndicator3.Indicator.new(
                "sleepguard-tray",
                icon_name,
                AppIndicator3.IndicatorCategory.SYSTEM_SERVICES,
            )
            self.indicator.set_status(AppIndicator3.IndicatorStatus.ACTIVE)
            self.indicator.set_menu(self.build_menu())
        else:
            self.status_icon = Gtk.StatusIcon()
            if os.path.exists(ICON_PATH):
                self.status_icon.set_from_file(ICON_PATH)
            else:
                self.status_icon.set_from_icon_name("security-high")
            self.status_icon.connect("popup-menu", self.on_popup_menu)

        GLib.timeout_add_seconds(2, self.on_tick)

    def build_menu(self):
        menu = Gtk.Menu()

        self.status_item = Gtk.MenuItem(label=f"Status: {self.status_label}")
        self.status_item.set_sensitive(False)
        menu.append(self.status_item)
        menu.append(Gtk.SeparatorMenuItem())

        for label, mode in [("Mode: Auto", "auto"), ("Mode: Always On", "always_on"), ("Mode: Paused", "paused")]:
            item = Gtk.MenuItem(label=label)
            item.connect("activate", lambda _, m=mode: self.set_mode(m))
            menu.append(item)

        menu.append(Gtk.SeparatorMenuItem())
        for label, mins in [("Timed Boost: 30 min", 30), ("Timed Boost: 1 hour", 60), ("Timed Boost: 2 hours", 120)]:
            item = Gtk.MenuItem(label=label)
            item.connect("activate", lambda _, m=mins: self.start_boost(m))
            menu.append(item)

        menu.append(Gtk.SeparatorMenuItem())
        quit_item = Gtk.MenuItem(label="Exit")
        quit_item.connect("activate", self.on_quit)
        menu.append(quit_item)

        menu.show_all()
        return menu

    def on_popup_menu(self, icon, button, time_val):
        menu = self.build_menu()
        menu.popup(None, None, None, None, button, time_val)

    def set_mode(self, mode):
        self.boost_until = None
        self.settings["mode"] = mode
        self.high_load_sec = 0.0
        self.cooldown_sec = 0.0
        self.auto_locked = False
        save_settings(self.settings)

    def start_boost(self, minutes):
        self.boost_until = time.monotonic() + minutes * 60.0
        self.settings["mode"] = "always_on"
        save_settings(self.settings)

    def apply_inhibit(self, should_guard):
        if should_guard and self.inhibit_proc is None:
            what = "idle:sleep" if self.settings.get("keep_display_on", True) else "sleep"
            try:
                self.inhibit_proc = subprocess.Popen(
                    ["systemd-inhibit", f"--what={what}", "--who=SleepGuard", "--why=Active task", "sleep", "infinity"],
                    stdout=subprocess.DEVNULL,
                    stderr=subprocess.DEVNULL,
                )
            except Exception:
                self.inhibit_proc = None
        elif not should_guard and self.inhibit_proc is not None:
            try:
                self.inhibit_proc.terminate()
                self.inhibit_proc.wait(timeout=2)
            except Exception:
                pass
            self.inhibit_proc = None

    def on_tick(self):
        now = time.monotonic()
        dt = max(0.5, min(10.0, now - self.last_tick))
        self.last_tick = now

        cpu = self.monitor.read_cpu_percent()
        net = self.monitor.read_network_mbps()
        matched = self.monitor.find_whitelisted(self.settings.get("whitelist", []))

        mode = self.settings.get("mode", "auto")
        should_guard = False

        if mode == "paused":
            self.status_label = "Paused"
        elif mode == "always_on":
            if self.boost_until is not None and now >= self.boost_until:
                self.boost_until = None
                self.settings["mode"] = "auto"
                save_settings(self.settings)
            else:
                should_guard = True
                self.status_label = "Always On"
        else:
            if matched:
                should_guard = True
                self.status_label = f"Whitelist: {matched[0]}"
            elif cpu >= self.settings.get("cpu_threshold", 20) or net >= self.settings.get("network_threshold_mbps", 2.0):
                self.cooldown_sec = 0.0
                self.high_load_sec += dt
                if self.high_load_sec >= self.settings.get("sustain_seconds", 60):
                    self.auto_locked = True
                should_guard = self.auto_locked
                self.status_label = f"Active (CPU {cpu:.0f}%)" if should_guard else f"Monitoring (CPU {cpu:.0f}%)"
            else:
                self.high_load_sec = 0.0
                if self.auto_locked:
                    self.cooldown_sec += dt
                    if self.cooldown_sec < self.settings.get("cooldown_seconds", 60):
                        should_guard = True
                        self.status_label = "Cooldown"
                    else:
                        self.auto_locked = False
                        self.status_label = f"Idle (CPU {cpu:.0f}%)"
                else:
                    self.status_label = f"Idle (CPU {cpu:.0f}%)"

        self.apply_inhibit(should_guard)
        if hasattr(self, "status_item"):
            self.status_item.set_label(f"Status: {self.status_label}")
        return True

    def on_quit(self, _):
        self.apply_inhibit(False)
        Gtk.main_quit()


if __name__ == "__main__":
    signal.signal(signal.SIGINT, signal.SIG_DFL)
    SleepGuardTray()
    Gtk.main()
