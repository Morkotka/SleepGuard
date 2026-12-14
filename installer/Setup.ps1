Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

[System.Windows.Forms.Application]::EnableVisualStyles()

$scriptRoot = Split-Path -Parent $PSScriptRoot
$installDir = Join-Path $env:LocalAppData "Programs\SleepGuard"
$exePath = Join-Path $installDir "SleepGuard.App.exe"
$startMenuShortcut = Join-Path $env:AppData "Microsoft\Windows\Start Menu\Programs\SleepGuard.lnk"
$desktopShortcut = Join-Path ([Environment]::GetFolderPath("Desktop")) "SleepGuard.lnk"

$form = New-Object System.Windows.Forms.Form
$form.Text = "SleepGuard Setup"
$form.Size = New-Object System.Drawing.Size(460, 310)
$form.StartPosition = "CenterScreen"
$form.FormBorderStyle = "FixedDialog"
$form.MaximizeBox = $false
$form.BackColor = [System.Drawing.Color]::FromArgb(32, 32, 32)
$form.ForeColor = [System.Drawing.Color]::White
$form.Font = New-Object System.Drawing.Font("Segoe UI", 9.5)

$title = New-Object System.Windows.Forms.Label
$title.Text = "SleepGuard Installer"
$title.Font = New-Object System.Drawing.Font("Segoe UI", 14, [System.Drawing.FontStyle]::Bold)
$title.Location = New-Object System.Drawing.Point(20, 18)
$title.AutoSize = $true
$form.Controls.Add($title)

$subtitle = New-Object System.Windows.Forms.Label
$subtitle.Text = "Smart CPU/GPU/Disk/Network sleep blocker for Windows 10/11"
$subtitle.ForeColor = [System.Drawing.Color]::FromArgb(180, 180, 180)
$subtitle.Location = New-Object System.Drawing.Point(20, 48)
$subtitle.AutoSize = $true
$form.Controls.Add($subtitle)

$chkDesktop = New-Object System.Windows.Forms.CheckBox
$chkDesktop.Text = "Create Desktop shortcut"
$chkDesktop.Checked = $false
$chkDesktop.Location = New-Object System.Drawing.Point(22, 88)
$chkDesktop.AutoSize = $true
$form.Controls.Add($chkDesktop)

$chkStartup = New-Object System.Windows.Forms.CheckBox
$chkStartup.Text = "Launch at Windows startup"
$chkStartup.Checked = $true
$chkStartup.Location = New-Object System.Drawing.Point(22, 114)
$chkStartup.AutoSize = $true
$form.Controls.Add($chkStartup)

$status = New-Object System.Windows.Forms.Label
$status.Text = "Ready to build and install to $installDir"
$status.ForeColor = [System.Drawing.Color]::FromArgb(180, 180, 180)
$status.Location = New-Object System.Drawing.Point(20, 150)
$status.Size = New-Object System.Drawing.Size(410, 40)
$form.Controls.Add($status)

$progress = New-Object System.Windows.Forms.ProgressBar
$progress.Location = New-Object System.Drawing.Point(20, 198)
$progress.Size = New-Object System.Drawing.Size(405, 18)
$progress.Style = "Marquee"
$progress.Visible = $false
$form.Controls.Add($progress)

$btnInstall = New-Object System.Windows.Forms.Button
$btnInstall.Text = "Install"
$btnInstall.Location = New-Object System.Drawing.Point(245, 228)
$btnInstall.Size = New-Object System.Drawing.Size(85, 32)
$btnInstall.BackColor = [System.Drawing.Color]::FromArgb(0, 120, 212)
$btnInstall.FlatStyle = "Flat"
$btnInstall.FlatAppearance.BorderSize = 0
$form.Controls.Add($btnInstall)

$btnClose = New-Object System.Windows.Forms.Button
$btnClose.Text = "Close"
$btnClose.Location = New-Object System.Drawing.Point(340, 228)
$btnClose.Size = New-Object System.Drawing.Size(85, 32)
$btnClose.BackColor = [System.Drawing.Color]::FromArgb(60, 60, 60)
$btnClose.FlatStyle = "Flat"
$btnClose.FlatAppearance.BorderSize = 0
$btnClose.Add_Click({ $form.Close() })
$form.Controls.Add($btnClose)

function Run-Dotnet {
    param([string]$Arguments)
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = "dotnet"
    $psi.Arguments = $Arguments
    $psi.WorkingDirectory = $scriptRoot
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.StandardOutputEncoding = [System.Text.Encoding]::UTF8
    $psi.StandardErrorEncoding = [System.Text.Encoding]::UTF8

    $proc = New-Object System.Diagnostics.Process
    $proc.StartInfo = $psi
    [void]$proc.Start()
    $outTask = $proc.StandardOutput.ReadToEndAsync()
    $errTask = $proc.StandardError.ReadToEndAsync()
    while (-not $proc.HasExited) {
        [System.Windows.Forms.Application]::DoEvents()
        Start-Sleep -Milliseconds 40
    }
    $proc.WaitForExit()
    $output = $outTask.GetAwaiter().GetResult() + "`n" + $errTask.GetAwaiter().GetResult()
    return @{ ExitCode = $proc.ExitCode; Output = $output.Trim() }
}

Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class ShellRefresh {
    [DllImport("shell32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    public static extern void SHChangeNotify(int wEventId, int uFlags, IntPtr dwItem1, IntPtr dwItem2);
}
"@ -ErrorAction SilentlyContinue

function Create-Shortcut {
    param([string]$ShortcutPath, [string]$TargetPath, [string]$IconPath)
    if (Test-Path $ShortcutPath) {
        Remove-Item -Path $ShortcutPath -Force -ErrorAction SilentlyContinue
    }
    $shell = New-Object -ComObject WScript.Shell
    $shortcut = $shell.CreateShortcut($ShortcutPath)
    $shortcut.TargetPath = $TargetPath
    $shortcut.WorkingDirectory = Split-Path -Parent $TargetPath
    $shortcut.IconLocation = "$IconPath,0"
    $shortcut.Save()
}

$btnInstall.Add_Click({
    $btnInstall.Enabled = $false
    $progress.Visible = $true

    try {
        $status.Text = "Stopping any running SleepGuard instance..."
        Get-Process -Name "SleepGuard.App" -ErrorAction SilentlyContinue | Stop-Process -Force

        $arch = [System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString().ToLower()
        $rid = if ($arch -eq "arm64") { "win-arm64" } else { "win-x64" }

        $status.Text = "Restoring NuGet packages ($rid)..."
        $res = Run-Dotnet "restore `"$scriptRoot\SleepGuard.sln`" -r $rid"
        if ($res.ExitCode -ne 0) {
            throw "Restore failed:`n$($res.Output)"
        }

        $status.Text = "Building and publishing SleepGuard..."
        if (-not (Test-Path $installDir)) {
            New-Item -ItemType Directory -Path $installDir -Force | Out-Null
        }
        $csproj = Join-Path $scriptRoot "src\SleepGuard.App\SleepGuard.App.csproj"
        $res = Run-Dotnet "publish `"$csproj`" -c Release -r $rid --self-contained false --no-restore -o `"$installDir`""
        if ($res.ExitCode -ne 0) {
            throw "Publish failed:`n$($res.Output)"
        }

        $iconSrc = Join-Path $scriptRoot "src\SleepGuard.App\Assets\app.ico"
        $iconDst = Join-Path $installDir "SleepGuard.ico"
        if (Test-Path $iconSrc) {
            Copy-Item -Path $iconSrc -Destination $iconDst -Force
        }
        $shortcutIcon = if (Test-Path $iconDst) { $iconDst } else { $exePath }

        Create-Shortcut -ShortcutPath $startMenuShortcut -TargetPath $exePath -IconPath $shortcutIcon
        if ($chkDesktop.Checked -or (Test-Path $desktopShortcut)) {
            Create-Shortcut -ShortcutPath $desktopShortcut -TargetPath $exePath -IconPath $shortcutIcon
        }
        try { [ShellRefresh]::SHChangeNotify(0x08000000, 0x0000, [IntPtr]::Zero, [IntPtr]::Zero) } catch {}
        Start-Process -FilePath "ie4uinit.exe" -ArgumentList "-ClearIconCache" -WindowStyle Hidden -ErrorAction SilentlyContinue
        Start-Process -FilePath "ie4uinit.exe" -ArgumentList "-show" -WindowStyle Hidden -ErrorAction SilentlyContinue

        $runKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
        if ($chkStartup.Checked) {
            Set-ItemProperty -Path $runKey -Name "SleepGuard" -Value "`"$exePath`""
        } else {
            Remove-ItemProperty -Path $runKey -Name "SleepGuard" -ErrorAction SilentlyContinue
        }

        Start-Process -FilePath $exePath
        $progress.Visible = $false
        $status.Text = "SleepGuard installed and launched in system tray!"
        $status.ForeColor = [System.Drawing.Color]::FromArgb(120, 220, 140)
    }
    catch {
        $progress.Visible = $false
        $btnInstall.Enabled = $true
        $status.Text = "Installation failed. See error details."
        $status.ForeColor = [System.Drawing.Color]::FromArgb(255, 110, 110)
        [System.Windows.Forms.MessageBox]::Show($_.Exception.Message, "SleepGuard Setup Error", "OK", "Error") | Out-Null
    }
})

[void]$form.ShowDialog()
