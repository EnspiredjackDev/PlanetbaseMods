param([string]$GameDir = $env:PLANETBASE_DIR, [string]$CompilerPath = $env:CSC_PATH)
$ErrorActionPreference = 'Stop'
try {
    . (Join-Path $PSScriptRoot 'windows-common.ps1')
    Assert-Windows
    $GameDir = Get-GameDirectory $GameDir
    Invoke-TweaksBuild $GameDir $GameDir $CompilerPath (Join-Path $script:ProjectDirectory 'build/PlanetbaseTweaks.dll')
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
}
