<#
.SYNOPSIS
    Create a restricted Kiosk user and configure Auto-Logon for the workstation.
#>

param (
    [string]$UserName = "KioskUser",
    [string]$Password = "Kiosk@2026!"
)

# Check admin privileges
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) {
    Write-Error "This script must be run as Administrator!"
    exit 1
}

Write-Host "Checking if user '$UserName' exists..." -ForegroundColor Cyan
$existingUser = Get-LocalUser -Name $UserName -ErrorAction SilentlyContinue

if (-not $existingUser) {
    Write-Host "Creating restricted local user: $UserName..." -ForegroundColor Cyan
    $securePwd = ConvertTo-SecureString $Password -AsPlainText -Force
    New-LocalUser -Name $UserName -Password $securePwd -FullName "Shmaata Lesson Kiosk" -Description "Dedicated user for the lesson kiosk workstation" -PasswordNeverExpires
    Add-LocalGroupMember -Group "Users" -Member $UserName
} else {
    Write-Host "User '$UserName' already exists." -ForegroundColor Yellow
}

Write-Host "Configuring Auto-Logon for '$UserName'..." -ForegroundColor Cyan
$regPath = "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon"
Set-ItemProperty -Path $regPath -Name "AutoAdminLogon" -Value "1"
Set-ItemProperty -Path $regPath -Name "DefaultUserName" -Value $UserName
Set-ItemProperty -Path $regPath -Name "DefaultPassword" -Value $Password

Write-Host "User setup and Auto-Logon configured successfully!" -ForegroundColor Green
