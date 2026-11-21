param([string]$GameDir = $env:PLANETBASE_DIR, [string]$CompilerPath = $env:CSC_PATH)
$ErrorActionPreference = 'Stop'
try {
    . (Join-Path $PSScriptRoot 'windows-common.ps1')
    Assert-Windows
    Invoke-TweaksInstall $GameDir $CompilerPath
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
}
