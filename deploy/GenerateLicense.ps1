<#
.SYNOPSIS
    יצירת קובץ רישיון (license.json) עבור מחשב הקיוסק הנוכחי.
.DESCRIPTION
    קורא את מזהי החומרה של המחשב (MAC, DiskSerial, BIOS UUID),
    מחשב MachineId ייחודי, חותם אותו ב-HMAC-SHA256, ויוצר license.json.

    יש להריץ סקריפט זה על מחשב הקיוסק לאחר ההתקנה.
.PARAMETER OutPath
    נתיב לשמירת קובץ license.json (ברירת מחדל: $env:LOCALAPPDATA\LessonKiosk\data\config\license.json)
.EXAMPLE
    .\deploy\GenerateLicense.ps1
#>
param(
    [string]$OutPath = "$env:LOCALAPPDATA\LessonKiosk\data\config\license.json"
)

# ─── HMAC Secret ──────────────────────────────────────────────
# חובה לשמור זהה לקבוע HmacSecret ב-LicenseService.cs !
$HmacSecret = "I SWEAR BY MY LIFE AND MY LOVE OF IT THAT I WILL NEVER LIVE FOR THE SAKE OF ANOTHER MAN, NOR ASK ANOTHER MAN TO LIVE FOR MINE."
# ──────────────────────────────────────────────────────────────

function Get-PrimaryMac {
    $adapters = Get-CimInstance -ClassName Win32_NetworkAdapter -Filter "PhysicalAdapter=True" -ErrorAction SilentlyContinue
    $macs = @()
    foreach ($a in $adapters) {
        if (-not [string]::IsNullOrWhiteSpace($a.MACAddress)) {
            $macs += $a.MACAddress.Replace(":", "").Replace("-", "").ToUpperInvariant()
        }
    }
    if ($macs.Count -gt 0) {
        [System.Array]::Sort($macs, [System.StringComparer]::Ordinal)
        return $macs[0]
    }
    return "NOMAC"
}

function Get-DiskSerial {
    $sysDrive = [System.IO.Path]::GetPathRoot($env:SystemRoot).TrimEnd('\')
    $disk = Get-CimInstance -ClassName Win32_LogicalDisk -Filter "DeviceID='$sysDrive'" -ErrorAction SilentlyContinue
    if ($disk -and $disk.VolumeSerialNumber) { return $disk.VolumeSerialNumber.ToUpper() }
    return "NODISK"
}

function Get-BiosUuid {
    $prod = Get-CimInstance -ClassName Win32_ComputerSystemProduct -ErrorAction SilentlyContinue
    if ($prod -and $prod.UUID -and
        $prod.UUID -notmatch "^[F0]{8}-" -and
        $prod.UUID -ne "00000000-0000-0000-0000-000000000000") {
        return $prod.UUID.ToUpper()
    }
    return "NOUUID"
}

function Compute-HmacSHA256 {
    param([string]$key, [string]$payload)
    $keyBytes = [System.Text.Encoding]::UTF8.GetBytes($key)
    $payloadBytes = [System.Text.Encoding]::UTF8.GetBytes($payload)
    $hmac = New-Object System.Security.Cryptography.HMACSHA256
    $hmac.Key = $keyBytes
    $hashBytes = $hmac.ComputeHash($payloadBytes)
    return [System.BitConverter]::ToString($hashBytes).Replace("-", "").ToLower()
}

function Compute-SHA256 {
    param([string]$text)
    $bytes = [System.Text.Encoding]::UTF8.GetBytes($text)
    $sha = [System.Security.Cryptography.SHA256]::Create()
    $hash = $sha.ComputeHash($bytes)
    return [System.BitConverter]::ToString($hash).Replace("-", "").ToLower()
}

# ─── איסוף מזהי חומרה ─────────────────────────────────────────
Write-Host "אוסף מזהי חומרה..." -ForegroundColor Cyan
$mac = Get-PrimaryMac
$diskSerial = Get-DiskSerial
$biosUuid = Get-BiosUuid

Write-Host "  MAC:         $mac"
Write-Host "  Disk Serial: $diskSerial"
Write-Host "  BIOS UUID:   $biosUuid"

# ─── חישוב MachineId ─────────────────────────────────────────
$raw = "$mac`:$diskSerial`:$biosUuid"
$machineId = Compute-SHA256 -text $raw

Write-Host "`nMachineId: $machineId" -ForegroundColor Yellow

# ─── חתימה ───────────────────────────────────────────────────
$issuedAt = [System.DateTimeOffset]::UtcNow.ToString("O")
$payload = "$machineId`:$issuedAt"
$signature = Compute-HmacSHA256 -key $HmacSecret -payload $payload

# ─── כתיבת license.json ───────────────────────────────────────
$licenseObj = [PSCustomObject]@{
    machineId = $machineId
    issuedAt  = $issuedAt
    signature = $signature
}

$outDir = [System.IO.Path]::GetDirectoryName($OutPath)
if (-not (Test-Path $outDir)) { New-Item $outDir -ItemType Directory -Force | Out-Null }

$licenseObj | ConvertTo-Json -Depth 2 | Set-Content -Path $OutPath -Encoding UTF8

Write-Host "`nרישיון נוצר בהצלחה: $OutPath" -ForegroundColor Green
Write-Host "שמור את קובץ זה במחשב זה בלבד. אל תעתיק אותו למחשבים אחרים."
