<#
.SYNOPSIS
    LessonKiosk - Full Uninstall & System Restore Script
.DESCRIPTION
    Removes the LessonKiosk application and restores all system settings:
      1. Terminates running kiosk processes
      2. Removes Shell Launcher WMI configuration (all entries)
      3. Disables Shell Launcher and DeviceLockdown Windows features
      4. Removes KioskUser account
      5. Removes Auto-Logon registry settings
      6. Restores default Windows shell for all users
      7. Removes C:\LessonKiosk application files
      8. Removes AppData kiosk data (logs, config, pending)
    Run this from an elevated PowerShell prompt.
#>

param(
    [string]$KioskUserName    = "KioskUser",
    [string]$KioskInstallDir  = "C:\LessonKiosk",
    [switch]$KeepData          # If set, preserves C:\LessonKiosk\data\lessons
)

$ErrorActionPreference = "Continue"  # Don't stop on non-critical errors

# --- Guard: must be Administrator ---
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) {
    Write-Error "This script must be run as Administrator!"
    exit 1
}

Write-Host ""
Write-Host "=== LessonKiosk Uninstall & System Restore ===" -ForegroundColor Cyan
Write-Host ""

# -------------------------------------------------------
# STEP 1: Kill running kiosk processes
# -------------------------------------------------------
Write-Host "[1/8] Terminating kiosk processes..." -ForegroundColor Yellow

foreach ($procName in @("LessonKiosk.App", "LessonKiosk.Watchdog")) {
    $procs = Get-Process -Name $procName -ErrorAction SilentlyContinue
    if ($procs) {
        $procs | Stop-Process -Force
        Write-Host "  Killed: $procName" -ForegroundColor Gray
    } else {
        Write-Host "  Not running: $procName" -ForegroundColor DarkGray
    }
}

# -------------------------------------------------------
# STEP 2: Remove Shell Launcher WMI configuration
# -------------------------------------------------------
Write-Host "[2/8] Removing Shell Launcher WMI configuration..." -ForegroundColor Yellow

try {
    $allEntries = Get-CimInstance -Namespace "root\standardcimv2\embedded" -ClassName "WESL_UserSetting" -ErrorAction SilentlyContinue
    if ($allEntries) {
        $count = @($allEntries).Count
        $allEntries | Remove-CimInstance -ErrorAction SilentlyContinue
        Write-Host "  Removed $count Shell Launcher entry/entries." -ForegroundColor Gray
    } else {
        Write-Host "  No Shell Launcher entries found." -ForegroundColor DarkGray
    }
}
catch {
    Write-Host "  Warning: Could not query Shell Launcher WMI namespace (may already be disabled): $_" -ForegroundColor DarkGray
}

# Disable Shell Launcher via WMI (best-effort)
try {
    $wmi = [wmiclass]"\\.\root\standardcimv2\embedded:WESL_UserSetting"
    $wmi.SetEnabled($false)
    Write-Host "  Shell Launcher disabled via WMI." -ForegroundColor Gray
}
catch {
    Write-Host "  Shell Launcher WMI disable skipped (already inactive)." -ForegroundColor DarkGray
}

# -------------------------------------------------------
# STEP 3: Disable Windows optional features
# -------------------------------------------------------
Write-Host "[3/8] Disabling Windows optional features..." -ForegroundColor Yellow

foreach ($feature in @("Client-EmbeddedShellLauncher", "Client-DeviceLockdown")) {
    try {
        $state = (Get-WindowsOptionalFeature -Online -FeatureName $feature -ErrorAction SilentlyContinue).State
        if ($state -eq "Enabled") {
            Disable-WindowsOptionalFeature -Online -FeatureName $feature -NoRestart | Out-Null
            Write-Host "  Disabled feature: $feature" -ForegroundColor Gray
        } else {
            Write-Host "  Feature already disabled: $feature" -ForegroundColor DarkGray
        }
    }
    catch {
        Write-Host "  Warning: Could not disable feature '$feature': $_" -ForegroundColor Yellow
    }
}

# -------------------------------------------------------
# STEP 4: Remove KioskUser account
# -------------------------------------------------------
Write-Host "[4/8] Removing KioskUser account..." -ForegroundColor Yellow

$kioskUser = Get-LocalUser -Name $KioskUserName -ErrorAction SilentlyContinue
if ($kioskUser) {
    Remove-LocalUser -Name $KioskUserName
    Write-Host "  Removed user: $KioskUserName" -ForegroundColor Gray

    # Also remove the user profile folder
    $profilePath = "C:\Users\$KioskUserName"
    if (Test-Path $profilePath) {
        try {
            Remove-Item $profilePath -Recurse -Force
            Write-Host "  Removed profile folder: $profilePath" -ForegroundColor Gray
        }
        catch {
            Write-Host "  Warning: Could not fully remove profile folder '$profilePath': $_" -ForegroundColor Yellow
            Write-Host "  You may need to delete it manually after a reboot." -ForegroundColor Yellow
        }
    }
} else {
    Write-Host "  User '$KioskUserName' not found." -ForegroundColor DarkGray
}

# -------------------------------------------------------
# STEP 5: Remove Auto-Logon registry settings
# -------------------------------------------------------
Write-Host "[5/8] Removing Auto-Logon registry settings..." -ForegroundColor Yellow

$regPath = "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon"
try {
    $currentAutoAdmin = (Get-ItemProperty -Path $regPath -Name "AutoAdminLogon" -ErrorAction SilentlyContinue).AutoAdminLogon
    if ($currentAutoAdmin -eq "1") {
        Set-ItemProperty -Path $regPath -Name "AutoAdminLogon" -Value "0"
        # Remove the stored password (security)
        Remove-ItemProperty -Path $regPath -Name "DefaultPassword" -ErrorAction SilentlyContinue
        # Clear DefaultUserName only if it pointed to KioskUser
        $currentDefaultUser = (Get-ItemProperty -Path $regPath -Name "DefaultUserName" -ErrorAction SilentlyContinue).DefaultUserName
        if ($currentDefaultUser -eq $KioskUserName) {
            Remove-ItemProperty -Path $regPath -Name "DefaultUserName" -ErrorAction SilentlyContinue
        }
        Write-Host "  Auto-Logon disabled and credentials cleared." -ForegroundColor Gray
    } else {
        Write-Host "  Auto-Logon was not enabled." -ForegroundColor DarkGray
    }
}
catch {
    Write-Host "  Warning: Could not modify Auto-Logon registry: $_" -ForegroundColor Yellow
}

# -------------------------------------------------------
# STEP 6: Restore default Windows shell for all users
# -------------------------------------------------------
Write-Host "[6/8] Restoring default Windows shell (explorer.exe)..." -ForegroundColor Yellow

# Ensure the system-wide shell is explorer.exe (in case it was ever changed)
try {
    $shellRegPath = "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon"
    $currentShell = (Get-ItemProperty -Path $shellRegPath -Name "Shell" -ErrorAction SilentlyContinue).Shell
    if ($currentShell -ne "explorer.exe") {
        Set-ItemProperty -Path $shellRegPath -Name "Shell" -Value "explorer.exe"
        Write-Host "  Restored HKLM Shell to explorer.exe (was: '$currentShell')." -ForegroundColor Gray
    } else {
        Write-Host "  System shell is already explorer.exe." -ForegroundColor DarkGray
    }
}
catch {
    Write-Host "  Warning: Could not restore shell registry: $_" -ForegroundColor Yellow
}

# -------------------------------------------------------
# STEP 7: Remove C:\LessonKiosk application files
# -------------------------------------------------------
Write-Host "[7/8] Removing application files from '$KioskInstallDir'..." -ForegroundColor Yellow

if (Test-Path $KioskInstallDir) {
    if ($KeepData) {
        # Remove everything except data\lessons
        $itemsToRemove = Get-ChildItem $KioskInstallDir | Where-Object { $_.Name -ne "data" }
        foreach ($item in $itemsToRemove) {
            Remove-Item $item.FullName -Recurse -Force -ErrorAction SilentlyContinue
        }
        # Remove data\ subfolders except lessons
        $dataDir = Join-Path $KioskInstallDir "data"
        if (Test-Path $dataDir) {
            Get-ChildItem $dataDir | Where-Object { $_.Name -ne "lessons" } | ForEach-Object {
                Remove-Item $_.FullName -Recurse -Force -ErrorAction SilentlyContinue
            }
        }
        Write-Host "  Removed app files. Preserved: $dataDir\lessons" -ForegroundColor Gray
    } else {
        Remove-Item $KioskInstallDir -Recurse -Force
        Write-Host "  Removed: $KioskInstallDir" -ForegroundColor Gray
    }
} else {
    Write-Host "  Install directory not found: $KioskInstallDir" -ForegroundColor DarkGray
}

# -------------------------------------------------------
# STEP 8: Remove AppData kiosk files (logs, config, pending)
# -------------------------------------------------------
Write-Host "[8/8] Removing kiosk AppData files..." -ForegroundColor Yellow

# App stores data under ProgramData or local AppData
$appDataPaths = @(
    "$env:ProgramData\LessonKiosk",
    "$env:LOCALAPPDATA\LessonKiosk",
    "C:\Users\$KioskUserName\AppData\Local\LessonKiosk",
    "C:\Users\$KioskUserName\AppData\Roaming\LessonKiosk"
)

foreach ($path in $appDataPaths) {
    if (Test-Path $path) {
        Remove-Item $path -Recurse -Force -ErrorAction SilentlyContinue
        Write-Host "  Removed: $path" -ForegroundColor Gray
    }
}

# Remove maintenance signal file if present
$signalFile = "C:\LessonKiosk\data\logs\maintenance_exit.signal"
if (Test-Path $signalFile) {
    Remove-Item $signalFile -Force -ErrorAction SilentlyContinue
}

# -------------------------------------------------------
# Done
# -------------------------------------------------------
Write-Host ""
Write-Host "=== Uninstall complete! ===" -ForegroundColor Green
Write-Host ""
Write-Host "Summary of actions performed:" -ForegroundColor White
Write-Host "  - Kiosk processes terminated" -ForegroundColor Gray
Write-Host "  - Shell Launcher WMI entries removed" -ForegroundColor Gray
Write-Host "  - Windows features disabled (Shell Launcher, DeviceLockdown)" -ForegroundColor Gray
Write-Host "  - KioskUser account removed" -ForegroundColor Gray
Write-Host "  - Auto-Logon registry cleared" -ForegroundColor Gray
Write-Host "  - System shell restored to explorer.exe" -ForegroundColor Gray
Write-Host "  - Application files removed from $KioskInstallDir" -ForegroundColor Gray
Write-Host ""
Write-Host "A system restart is recommended to fully apply feature removal." -ForegroundColor Yellow
Write-Host ""
