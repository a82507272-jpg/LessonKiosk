<#
.SYNOPSIS
    LessonKiosk Version Bump Script
.DESCRIPTION
    Increments or sets the application version across all project files:
    - Directory.Build.props (Version, AssemblyVersion, FileVersion)
    - AdminAndSystemCommands.cs (appVersion in getSystemInfo response)
    - WebBridgeTests.cs (xUnit test assertion)
    - ui/kiosk/index.html (Status bar initial display)
    - ui/admin/index.html (Status bar initial display)
    - publish and LessonKiosk folders (if present)

.PARAMETER TargetVersion
    Optional explicit version string to set (e.g. "1.1.0" or "1.2.0").

.PARAMETER Type
    Which component to bump when TargetVersion is not specified.
    Default: "Minor" (e.g. 1.0.0 -> 1.1.0).
    Options: Minor, Patch, Major.

.PARAMETER DryRun
    Preview changes without modifying files.

.PARAMETER Build
    Run dotnet build after updating for instant verification.

.EXAMPLE
    # Default: bumps minor version (1.0.0 -> 1.1.0)
    .\deploy\bump-version.ps1

.EXAMPLE
    # Bump patch version (1.0.0 -> 1.0.1)
    .\deploy\bump-version.ps1 -Type Patch

.EXAMPLE
    # Explicit target version
    .\deploy\bump-version.ps1 1.2.0

.EXAMPLE
    # Dry run
    .\deploy\bump-version.ps1 -DryRun
#>

[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [string]$TargetVersion,

    [ValidateSet("Minor", "Patch", "Major")]
    [string]$Type = "Minor",

    [switch]$DryRun,

    [switch]$Build
)

$ErrorActionPreference = "Stop"

# Determine repository root
$scriptDir = $PSScriptRoot
if (-not $scriptDir) { $scriptDir = (Get-Location).Path }
$repoRoot = if (Test-Path (Join-Path $scriptDir "Directory.Build.props")) {
    $scriptDir
} else {
    Split-Path $scriptDir -Parent
}

$propsPath = Join-Path $repoRoot "Directory.Build.props"
if (-not (Test-Path $propsPath)) {
    Write-Error "Could not find Directory.Build.props at: $propsPath"
    exit 1
}

# 1. Read current version
$propsContent = [System.IO.File]::ReadAllText($propsPath, [System.Text.Encoding]::UTF8)
$currentVersion = $null
if ($propsContent -match '<Version>([^<]+)</Version>') {
    $currentVersion = $Matches[1].Trim()
} else {
    $adminCommandsPath = Join-Path $repoRoot "src\LessonKiosk.Presentation\WebBridge\Commands\AdminAndSystemCommands.cs"
    if (Test-Path $adminCommandsPath) {
        $csContent = [System.IO.File]::ReadAllText($adminCommandsPath, [System.Text.Encoding]::UTF8)
        if ($csContent -match 'appVersion\s*=\s*"([^"]+)"') {
            $currentVersion = $Matches[1].Trim()
        }
    }
}

if (-not $currentVersion) {
    $currentVersion = "1.0.0"
}

Write-Host "=============================================" -ForegroundColor Cyan
Write-Host "  LessonKiosk - Version Bump Utility  " -ForegroundColor Cyan
Write-Host "=============================================" -ForegroundColor Cyan
Write-Host "Current detected version: $currentVersion" -ForegroundColor Yellow

# 2. Determine new version
$newVersion = $null

if ($TargetVersion) {
    if ($TargetVersion -notmatch '^\d+\.\d+(\.\d+)?$') {
        Write-Error "Invalid version format '$TargetVersion'. Expected X.Y or X.Y.Z (e.g. 1.1.0)"
        exit 1
    }
    $parts = $TargetVersion.Split('.')
    if ($parts.Length -eq 2) {
        $newVersion = "$($parts[0]).$($parts[1]).0"
    } else {
        $newVersion = $TargetVersion
    }
    Write-Host "Target version (explicit): $newVersion" -ForegroundColor Green
} else {
    $vParts = $currentVersion.Split('.')
    $major = if ($vParts.Length -ge 1) { [int]$vParts[0] } else { 1 }
    $minor = if ($vParts.Length -ge 2) { [int]$vParts[1] } else { 0 }
    $patch = if ($vParts.Length -ge 3) { [int]$vParts[2] } else { 0 }

    switch ($Type) {
        "Minor" {
            $minor++
            $patch = 0
            Write-Host "Bumping Minor version ($Type): $currentVersion -> $major.$minor.$patch" -ForegroundColor Green
        }
        "Patch" {
            $patch++
            Write-Host "Bumping Patch version ($Type): $currentVersion -> $major.$minor.$patch" -ForegroundColor Green
        }
        "Major" {
            $major++
            $minor = 0
            $patch = 0
            Write-Host "Bumping Major version ($Type): $currentVersion -> $major.$minor.$patch" -ForegroundColor Green
        }
    }

    $newVersion = "$major.$minor.$patch"
}

$newFourPartVersion = "$newVersion.0"
Write-Host "New version to apply:     $newVersion (Assembly: $newFourPartVersion)`n" -ForegroundColor Green

if ($DryRun) {
    Write-Host "[DryRun Mode Enabled - No files will be modified]`n" -ForegroundColor Magenta
}

$utf8NoBom = [System.Text.UTF8Encoding]::new($false)

function Update-FileContent {
    param(
        [string]$FilePath,
        [string]$Description,
        [scriptblock]$Transform
    )

    if (-not (Test-Path $FilePath)) {
        Write-Host "  [-] Skipped: ${Description} (File not found)" -ForegroundColor DarkGray
        return
    }

    $content = [System.IO.File]::ReadAllText($FilePath, [System.Text.Encoding]::UTF8)
    $modified = & $Transform $content

    if ($modified -eq $content) {
        Write-Host "  [!] ${Description}: No change needed or pattern did not match" -ForegroundColor DarkYellow
    } else {
        if (-not $DryRun) {
            [System.IO.File]::WriteAllText($FilePath, $modified, $utf8NoBom)
            Write-Host "  [OK] ${Description} updated successfully" -ForegroundColor Green
        } else {
            Write-Host "  [DryRun] ${Description} will be updated" -ForegroundColor Cyan
        }
    }
}

Write-Host "Updating project files..." -ForegroundColor Yellow

# 1. Directory.Build.props
Update-FileContent `
    -FilePath (Join-Path $repoRoot "Directory.Build.props") `
    -Description "Directory.Build.props" `
    -Transform {
        param($txt)
        $txt = [regex]::Replace($txt, '<Version>([^<]*)</Version>', "<Version>$newVersion</Version>")
        $txt = [regex]::Replace($txt, '<AssemblyVersion>([^<]*)</AssemblyVersion>', "<AssemblyVersion>$newFourPartVersion</AssemblyVersion>")
        $txt = [regex]::Replace($txt, '<FileVersion>([^<]*)</FileVersion>', "<FileVersion>$newFourPartVersion</FileVersion>")
        return $txt
    }

# 2. AdminAndSystemCommands.cs
Update-FileContent `
    -FilePath (Join-Path $repoRoot "src\LessonKiosk.Presentation\WebBridge\Commands\AdminAndSystemCommands.cs") `
    -Description "src\LessonKiosk.Presentation\WebBridge\Commands\AdminAndSystemCommands.cs" `
    -Transform {
        param($txt)
        $replacement = 'appVersion = "' + $newVersion + '"'
        return [regex]::Replace($txt, 'appVersion\s*=\s*"[^"]+"', $replacement)
    }

# 3. WebBridgeTests.cs
Update-FileContent `
    -FilePath (Join-Path $repoRoot "src\LessonKiosk.Tests\WebBridgeTests.cs") `
    -Description "src\LessonKiosk.Tests\WebBridgeTests.cs" `
    -Transform {
        param($txt)
        $replacement = '${1}"' + $newVersion + '"'
        return [regex]::Replace($txt, '(a\.GetString\(\)\s*==\s*)"[^"]+"', $replacement)
    }

# 4. Search and update all index.html files (in ui/, publish/, publish-obfuscated/, LessonKiosk/)
$candidateDirs = @(
    (Join-Path $repoRoot "ui"),
    (Join-Path $repoRoot "publish"),
    (Join-Path $repoRoot "publish-obfuscated"),
    (Join-Path $repoRoot "LessonKiosk")
)

foreach ($cDir in $candidateDirs) {
    if (Test-Path $cDir) {
        $htmlFiles = Get-ChildItem -Path $cDir -Recurse -Filter "index.html" -ErrorAction SilentlyContinue
        foreach ($file in $htmlFiles) {
            $rel = $file.FullName.Substring($repoRoot.Length).TrimStart('\', '/')
            Update-FileContent `
                -FilePath $file.FullName `
                -Description $rel `
                -Transform {
                    param($txt)
                    $replacement = '${1}' + $newVersion + '${2}'
                    $txt = [regex]::Replace($txt, '(<span\s+id="stat-app-version">[^<]*?\b)\d+\.\d+(?:\.\d+)?(</span>)', $replacement)
                    $txt = [regex]::Replace($txt, '(<span\s+id="admin-stat-app-version">[^<]*?\b)\d+\.\d+(?:\.\d+)?(</span>)', $replacement)
                    return $txt
                }
        }
    }
}

Write-Host "`nVersion update finished! Current version is now: $newVersion" -ForegroundColor Green

# Optional validation via dotnet build
if ($Build -and -not $DryRun) {
    Write-Host "`nRunning build verification (dotnet build)..." -ForegroundColor Yellow
    dotnet build (Join-Path $repoRoot "LessonKiosk.sln") --no-restore
    if ($LASTEXITCODE -eq 0) {
        Write-Host "Build verification succeeded!" -ForegroundColor Green
    } else {
        Write-Error "dotnet build failed after version update."
        exit $LASTEXITCODE
    }
}
