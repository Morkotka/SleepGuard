#!/usr/bin/env bash
set -e

INSTALL_DIR="$HOME/.local/share/sleepguard"
BIN_LINK="$HOME/.local/bin/sleepguard"
DESKTOP_FILE="$HOME/.local/share/applications/sleepguard.desktop"
AUTOSTART_FILE="$HOME/.config/autostart/sleepguard.desktop"

echo "Installing SleepGuard for Linux..."

if command -v apt-get >/dev/null 2>&1; then
    sudo apt-get update
    sudo apt-get install -y python3-gi gir1.2-gtk-3.0 gir1.2-ayatanaappindicator3-0.1 || sudo apt-get install -y python3-gi gir1.2-gtk-3.0 gir1.2-appindicator3-0.1
elif command -v dnf >/dev/null 2>&1; then
    sudo dnf install -y python3-gobject gtk3 libappindicator-gtk3
elif command -v pacman >/dev/null 2>&1; then
    sudo pacman -S --needed --noconfirm python-gobject gtk3 libappindicator-gtk3
fi

mkdir -p "$INSTALL_DIR" "$HOME/.local/bin" "$HOME/.local/share/applications" "$HOME/.config/autostart"
cp linux/sleepguard.py "$INSTALL_DIR/sleepguard.py"
cp linux/icon.png "$INSTALL_DIR/icon.png"
chmod +x "$INSTALL_DIR/sleepguard.py"

ln -sf "$INSTALL_DIR/sleepguard.py" "$BIN_LINK"

cat > "$DESKTOP_FILE" <<EOF
[Desktop Entry]
Type=Application
Name=SleepGuard
Comment=Smart sleep blocker for heavy tasks
Exec=python3 $INSTALL_DIR/sleepguard.py
Icon=$INSTALL_DIR/icon.png
Terminal=false
Categories=Utility;System;
EOF

cp "$DESKTOP_FILE" "$AUTOSTART_FILE"

nohup python3 "$INSTALL_DIR/sleepguard.py" >/dev/null 2>&1 &
echo "SleepGuard installed and started in system tray!"
