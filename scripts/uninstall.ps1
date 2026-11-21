param([string]$GameDir = $env:PLANETBASE_DIR)
$ErrorActionPreference = 'Stop'
try {
    . (Join-Path $PSScriptRoot 'windows-common.ps1')
    Assert-Windows
    Invoke-TweaksUninstall $GameDir
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
}
