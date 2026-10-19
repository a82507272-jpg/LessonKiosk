<#
.SYNOPSIS
    LessonKiosk Version Bump Helper (Root Shortcut)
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

$targetScript = Join-Path $PSScriptRoot "deploy\bump-version.ps1"
& $targetScript @PSBoundParameters
