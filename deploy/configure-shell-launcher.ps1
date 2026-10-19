<#
.SYNOPSIS
    Configure Windows Shell Launcher for the Shmaata Kiosk workstation.
.DESCRIPTION
    Enables Client-EmbeddedFeatures (parent) then Client-EmbeddedShellLauncher,
    then configures LessonKiosk.Watchdog.exe as the primary shell for the kiosk user.
    Exit code 100 -> Explorer (admin maintenance mode)
    Exit code 101 -> Explorer (software update mode)
    Exit code 102 -> Restart (system maintenance)
    Default action -> Restart shell (on unexpected crash)
#>

param (
    [string]$UserName = "KioskUser",
    [string]$AppPath = "C:\LessonKiosk\LessonKiosk.Watchdog.exe"
)

$ErrorActionPreference = "Stop"

# Check admin privileges
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) {
    Write-Error "This script must be run as Administrator!"
    exit 1
}

# Verify the kiosk user exists
$existingUser = Get-LocalUser -Name $UserName -ErrorAction SilentlyContinue
if (-not $existingUser) {
    Write-Error "User '$UserName' does not exist. Run setup-kiosk-user.ps1 first!"
    exit 1
}

# Enable parent feature first, then Shell Launcher
Write-Host "[1/3] Enabling Client-DeviceLockdown (parent feature)..." -ForegroundColor Cyan
$result1 = Enable-WindowsOptionalFeature -Online -FeatureName "Client-DeviceLockdown" -NoRestart
if ($result1.RestartNeeded) {
    Write-Host ""
    Write-Host "*** A system restart is required after enabling Client-DeviceLockdown. ***" -ForegroundColor Yellow
    Write-Host "Please restart and then run this script again to finish configuration." -ForegroundColor Yellow
    exit 0
}

Write-Host "[2/3] Enabling Client-EmbeddedShellLauncher..." -ForegroundColor Cyan
$result2 = Enable-WindowsOptionalFeature -Online -FeatureName "Client-EmbeddedShellLauncher" -NoRestart
if ($result2.RestartNeeded) {
    Write-Host ""
    Write-Host "*** A system restart is required to complete feature installation. ***" -ForegroundColor Yellow
    Write-Host "Please restart and then run this script again to finish WMI configuration." -ForegroundColor Yellow
    exit 0
}
Write-Host "Shell Launcher feature enabled." -ForegroundColor Green

# Resolve user SID
$objUser = New-Object System.Security.Principal.NTAccount($UserName)
$strSID = $objUser.Translate([System.Security.Principal.SecurityIdentifier]).Value
Write-Host "[2/3] Resolved SID for '$UserName': $strSID" -ForegroundColor Gray

# Connect to Shell Launcher WMI namespace
Write-Host "[3/3] Configuring Shell Launcher via WMI..." -ForegroundColor Cyan
Start-Sleep -Seconds 2  # Give WMI time to register the new namespace
$ShellLauncherClass = [wmiclass]"\\.\root\standardcimv2\embedded:WESL_UserSetting"

# Remove any existing configuration for this user
try {
    $existing = Get-CimInstance -Namespace "root\standardcimv2\embedded" -ClassName "WESL_UserSetting" -Filter "Sid='$strSID'" -ErrorAction SilentlyContinue
    if ($existing) {
        $existing | Remove-CimInstance
        Write-Host "Removed existing Shell Launcher config for $UserName." -ForegroundColor Yellow
    }
}
catch {}

# Shell Launcher Action values:
#   0 = Restart Shell (relaunch the kiosk app)
#   1 = Restart Device
#   2 = Shutdown Device
#   3 = Do Nothing (leave session open - used when the app launches explorer.exe itself)

# --- KioskUser: Watchdog as shell ---
[int[]]$customCodes   = @(100, 101, 102)
[int[]]$customActions = @(3,   3,   1  )
#  100 (AdminRequested)   -> 3 (DoNothing: Watchdog will launch explorer.exe before exiting)
#  101 (SoftwareUpdate)   -> 3 (DoNothing: same as above)
#  102 (SystemMaintenance)-> 1 (Restart Device)
#  Default               -> 0 (Restart Shell: on unexpected crash, relaunch kiosk)
$defaultAction = 0

$ShellLauncherClass.SetCustomShell($strSID, $AppPath, $customCodes, $customActions, $defaultAction)
Write-Host "  KioskUser shell set to: $AppPath" -ForegroundColor Gray

# --- Default SID (S-1-0-0): all other users get explorer.exe ---
# S-1-0-0 is Shell Launcher's catch-all fallback for any user not explicitly configured.
# This ensures Administrator, 'temporary', and any future accounts get a normal desktop.
$defaultUserSID = "S-1-0-0"
try {
    $existingDefault = Get-CimInstance -Namespace "root\standardcimv2\embedded" -ClassName "WESL_UserSetting" -Filter "Sid='$defaultUserSID'" -ErrorAction SilentlyContinue
    if ($existingDefault) { $existingDefault | Remove-CimInstance }

    $ShellLauncherClass.SetCustomShell($defaultUserSID, "explorer.exe", $null, $null, 0)
    Write-Host "  Default (all other users) shell set to: explorer.exe" -ForegroundColor Gray
}
catch {
    Write-Host "  Warning: Could not set default shell: $_" -ForegroundColor Yellow
}

# Enable Shell Launcher globally
$ShellLauncherClass.SetEnabled($true)

Write-Host ""
Write-Host "Shell Launcher configured successfully!" -ForegroundColor Green
Write-Host "  Kiosk app    : $AppPath" -ForegroundColor Green
Write-Host "  KioskUser    : $UserName (SID: $strSID)" -ForegroundColor Green
Write-Host "  All others   : explorer.exe (via default SID S-1-0-0)" -ForegroundColor Green
Write-Host ""
Write-Host "Restart the machine to apply. KioskUser will auto-login into the kiosk." -ForegroundColor Yellow
Write-Host "To exit maintenance mode: the app launches explorer.exe then exits with code 100." -ForegroundColor Cyan
