$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../../scripts/windows-common.ps1')
Assert-Windows
$game = Get-GameDirectory $env:PLANETBASE_DIR 6>$null
$compiler = $env:CSC_PATH
if (!$compiler) {
    $compiler = Join-Path ([Environment]::GetFolderPath('Windows')) 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
}
@{ game = $game; compiler = $compiler } | ConvertTo-Json -Compress
