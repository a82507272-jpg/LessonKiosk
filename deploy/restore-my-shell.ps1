<#
.SYNOPSIS
    Restores Explorer shell for ALL users except KioskUser.
    Uses Shell Launcher's default SID (S-1-0-0) to set explorer.exe as the fallback
    shell for every user that doesn't have an explicit custom shell configured.
    Run this from an elevated PowerShell prompt.
#>

$ErrorActionPreference = "Stop"

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) {
    Write-Error "Must be run as Administrator!"
    exit 1
}

Write-Host "Connecting to Shell Launcher WMI..." -ForegroundColor Cyan
$wmi = [wmiclass]"\\.\root\standardcimv2\embedded:WESL_UserSetting"

# The "default" SID (S-1-0-0) is Shell Launcher's fallback for any user
# not explicitly configured. Setting it to explorer.exe means every user
# other than KioskUser will get a normal Windows desktop.
$defaultSID = "S-1-0-0"

# Remove existing default entry if any
try {
    $existing = Get-CimInstance -Namespace "root\standardcimv2\embedded" -ClassName "WESL_UserSetting" -Filter "Sid='$defaultSID'" -ErrorAction SilentlyContinue
    if ($existing) {
        $existing | Remove-CimInstance
        Write-Host "Removed existing default Shell Launcher entry." -ForegroundColor Yellow
    }
}
catch {}

# Set default shell to explorer.exe for all non-kiosk users
$wmi.SetCustomShell($defaultSID, "explorer.exe", $null, $null, 0)

Write-Host ""
Write-Host "Done! All users (except KioskUser) will now get explorer.exe as their shell." -ForegroundColor Green
Write-Host "Log off and log back in to apply the change." -ForegroundColor Yellow
