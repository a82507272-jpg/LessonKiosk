<#
.SYNOPSIS
    LessonKiosk - Single-File Obfuscated Release Build Script
.DESCRIPTION
    1. dotnet build -> compiles Release win-x64 assemblies
    2. Obfuscar -> obfuscates LessonKiosk assemblies in-place in bin/
    3. dotnet publish --no-build -> bundles entire runtime, native libs and obfuscated assemblies into a single LessonKiosk.App.exe
    4. Copies/cleans final release: ONLY LessonKiosk.App.exe, ui/ (minified), and data/
    5. JavaScript Minification in ui/
.EXAMPLE
    .\deploy\build-release.ps1
#>

param(
    [string]$Configuration = "Release",
    [string]$Runtime       = "win-x64",
    [switch]$SkipObfuscation = $false
)

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent

$appVer = "1.0.0"
$propsPath = Join-Path $root "Directory.Build.props"
if (Test-Path $propsPath) {
    if ((Get-Content $propsPath -Raw -Encoding UTF8) -match '<Version>([^<]+)</Version>') {
        $appVer = $Matches[1].Trim()
    }
}

Write-Host "=== LessonKiosk Release Build v$appVer (Single-File) ===" -ForegroundColor Cyan

# --- Step 0: Build React UI ---
Write-Host "`n[0/4] Building React UI (npm run build)..." -ForegroundColor Yellow
$uiDir = Join-Path $root "ui"
if (Test-Path (Join-Path $uiDir "package.json")) {
    $npmCmd = "npm"
    if (-not (Get-Command npm -ErrorAction SilentlyContinue) -and (Test-Path "C:\Program Files\nodejs\npm.cmd")) {
        $npmCmd = "C:\Program Files\nodejs\npm.cmd"
    }
    Push-Location $uiDir
    try {
        & $npmCmd run build
        if ($LASTEXITCODE -ne 0) {
            Write-Error "UI build failed (exit code $LASTEXITCODE)"
            exit 1
        }
    } finally {
        Pop-Location
    }
}

# --- Step 1: dotnet build ---
Write-Host "`n[1/4] Compiling project (dotnet build)..." -ForegroundColor Yellow

$binDir = Join-Path $root "src\LessonKiosk.App\bin\$Configuration\net8.0-windows\$Runtime"

dotnet build "$root\src\LessonKiosk.App" `
    -c $Configuration `
    -r $Runtime

dotnet build "$root\src\LessonKiosk.Watchdog" `
    -c $Configuration `
    -r $Runtime

if ($LASTEXITCODE -ne 0) {
    Write-Error "dotnet build failed (exit code $LASTEXITCODE)"
    exit 1
}

# --- Step 2: In-place Obfuscation (Optional) ---
$obfuscarInstalled = [bool](Get-Command obfuscar.console -ErrorAction SilentlyContinue)

if (-not $SkipObfuscation -and $obfuscarInstalled) {
    Write-Host "`n[2/4] Running Obfuscar on compiled assemblies..." -ForegroundColor Yellow

    $obfuscarConfig = Join-Path $root "deploy\obfuscar.xml"
    if (Test-Path $obfuscarConfig) {
        [xml]$xml = Get-Content $obfuscarConfig -Encoding UTF8
        foreach ($var in $xml.Obfuscator.Var) {
            if ($var.GetAttribute("name") -eq "InPath")  { $var.SetAttribute("value", $binDir) }
            if ($var.GetAttribute("name") -eq "OutPath") { $var.SetAttribute("value", $binDir) }
        }
        $tempConfig = Join-Path $env:TEMP "obfuscar_temp.xml"
        $xml.Save($tempConfig)

        & obfuscar.console $tempConfig
        if ($LASTEXITCODE -ne 0) {
            Write-Warning "Obfuscar failed (exit code $LASTEXITCODE). Continuing without obfuscation."
        } else {
            Write-Host "Obfuscation complete in $binDir" -ForegroundColor Green
        }
    }
} else {
    Write-Host "`n[2/4] Obfuscar not found or skipped. Continuing with clean Release assemblies..." -ForegroundColor Yellow
}

# --- Step 3: Single-File Publish (Bundling) ---
Write-Host "`n[3/4] Bundling into single-file executable (dotnet publish)..." -ForegroundColor Yellow

$defaultPublish = Join-Path $binDir "publish"
if (Test-Path $defaultPublish) { Remove-Item $defaultPublish -Recurse -Force }

dotnet publish "$root\src\LessonKiosk.App" `
    -c $Configuration `
    -r $Runtime `
    --no-build `
    --self-contained `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none `
    -p:DebugSymbols=false

if ($LASTEXITCODE -ne 0) {
    Write-Error "dotnet publish failed (exit code $LASTEXITCODE)"
    exit 1
}

$watchdogBinDir = Join-Path $root "src\LessonKiosk.Watchdog\bin\$Configuration\net8.0-windows\$Runtime"
$watchdogPublish = Join-Path $watchdogBinDir "publish"
if (Test-Path $watchdogPublish) { Remove-Item $watchdogPublish -Recurse -Force }

dotnet publish "$root\src\LessonKiosk.Watchdog" `
    -c $Configuration `
    -r $Runtime `
    --no-build `
    --self-contained `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none `
    -p:DebugSymbols=false

if ($LASTEXITCODE -ne 0) {
    Write-Error "dotnet publish watchdog failed (exit code $LASTEXITCODE)"
    exit 1
}

# --- Step 4: Clean Release Assembly (Only exe + ui + data) ---
Write-Host "`n[4/4] Assembling clean release folder (exe, ui/, data/)..." -ForegroundColor Yellow

$releaseDir = Join-Path $root "publish-obfuscated"
if (Test-Path $releaseDir) { Remove-Item $releaseDir -Recurse -Force }
New-Item $releaseDir -ItemType Directory | Out-Null

# 1. Copy single executables (App + Watchdog)
Copy-Item (Join-Path $defaultPublish "LessonKiosk.App.exe") -Destination $releaseDir -Force
Copy-Item (Join-Path $watchdogPublish "LessonKiosk.Watchdog.exe") -Destination $releaseDir -Force

# 2. Copy ui/ folder (prefer built dist)
$uiSrc = Join-Path $defaultPublish "ui"
if (-not (Test-Path $uiSrc)) { $uiSrc = Join-Path $root "ui\dist" }
if (-not (Test-Path $uiSrc)) { $uiSrc = Join-Path $root "ui" }
Copy-Item $uiSrc -Destination (Join-Path $releaseDir "ui") -Recurse -Force

# 3. Create clean data/ directory structure
$dataDir = Join-Path $releaseDir "data"
New-Item (Join-Path $dataDir "config") -ItemType Directory -Force | Out-Null
New-Item (Join-Path $dataDir "lessons") -ItemType Directory -Force | Out-Null
New-Item (Join-Path $dataDir "pending") -ItemType Directory -Force | Out-Null
New-Item (Join-Path $dataDir "logs") -ItemType Directory -Force | Out-Null

# --- Step 5: JavaScript Minification / Validation ---
Write-Host "`nValidating UI bundle..." -ForegroundColor Yellow

$uiOutputDir = Join-Path $releaseDir "ui"
if (Test-Path $uiOutputDir) {
    if (Test-Path (Join-Path $root "ui\dist")) {
        Write-Host "UI assets are already production-minified by Vite." -ForegroundColor Green
    } else {
        $jsFiles = Get-ChildItem -Path $uiOutputDir -Recurse -Filter "*.js"
        $count = 0
        foreach ($jsFile in $jsFiles) {
            $content = Get-Content $jsFile.FullName -Raw -Encoding UTF8
            $content = [regex]::Replace($content, '/\*[\s\S]*?\*/', '')
            $content = [regex]::Replace($content, '(?<!:)//[^\r\n]*', '')
            $content = [regex]::Replace($content, '(\r?\n\s*){2,}', "`n")
            $lines = $content -split "`n" | ForEach-Object { $_.Trim() } | Where-Object { $_ -ne '' }
            $content = $lines -join "`n"
            Set-Content -Path $jsFile.FullName -Value $content -Encoding UTF8 -NoNewline
            $count++
        }
        Write-Host "Minified $count JavaScript file(s)" -ForegroundColor Green
    }
}

# Also mirror to publish/ for standard paths
$publishDir = Join-Path $root "publish"
if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
Copy-Item $releaseDir -Destination $publishDir -Recurse -Force

Write-Host "`n=== Build complete! ===" -ForegroundColor Cyan
Write-Host "Single-file release ready at: $releaseDir" -ForegroundColor Green
Write-Host "Also mirrored at: $publishDir" -ForegroundColor Green
