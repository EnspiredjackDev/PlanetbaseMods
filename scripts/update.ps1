param([string]$GameDir = $env:PLANETBASE_DIR, [string]$CompilerPath = $env:CSC_PATH)
$ErrorActionPreference = 'Stop'
try {
    . (Join-Path $PSScriptRoot 'windows-common.ps1')
    Assert-Windows
    if (!(Get-Command git -CommandType Application -ErrorAction SilentlyContinue)) {
        throw 'Git is required. Install Git for Windows and clone the repository first.'
    }
    function Invoke-UpdateGit {
        # Git emits diagnostics directly; only stdout is returned to the caller.
        & git -C $script:ProjectDirectory @args
        if ($LASTEXITCODE -ne 0) { throw 'Git update failed; the installed mod was not changed.' }
    }
    $root = Invoke-UpdateGit rev-parse --show-toplevel
    if ([IO.Path]::GetFullPath($root) -ne [IO.Path]::GetFullPath($script:ProjectDirectory)) {
        throw 'This project must be the root of its Git clone; downloaded ZIPs cannot use git pull.'
    }
    $null = Invoke-UpdateGit symbolic-ref --quiet HEAD
    $null = Invoke-UpdateGit rev-parse --verify '@{upstream}'
    $changes = @(Invoke-UpdateGit status --porcelain --untracked-files=normal)
    if ($changes.Count) { throw 'Commit or stash local changes (including untracked files) before updating.' }
    Assert-GameClosed
    $GameDir = Get-GameDirectory $GameDir
    Write-Host 'Checking for Planetbase Tweaks updates...'
    Invoke-UpdateGit pull --ff-only --no-rebase --no-autostash | Out-Host
    $revision = Invoke-UpdateGit rev-parse HEAD
    $marker = Join-Path $GameDir 'BepInEx/.planetbase-tweaks-install'
    $plugin = Join-Path $GameDir 'BepInEx/plugins/PlanetbaseTweaks.dll'
    $record = Read-InstallRecord $marker
    if ($record['source_revision'] -eq $revision -and (Test-FileHash $plugin $record['plugin_hash'])) {
        Write-Host 'Planetbase Tweaks is already up to date; no rebuild needed.'
    } else {
        Write-Host 'Building and installing the current revision...'
        # A fresh process loads the installer and shared code just pulled from Git.
        $shell = (Get-Process -Id $PID).Path
        $installerArguments = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File',
            (Join-Path $PSScriptRoot 'install.ps1'), '-GameDir', $GameDir)
        # Windows PowerShell 5.1 drops an empty native-command argument, leaving
        # a bare -CompilerPath switch. Omit the optional parameter so the
        # installer can discover the default .NET Framework compiler itself.
        if ($CompilerPath) { $installerArguments += @('-CompilerPath', $CompilerPath) }
        & $shell @installerArguments
        if ($LASTEXITCODE -ne 0) {
            throw 'Installation failed. Fix the reported problem and run update.cmd again to retry.'
        }
        Add-Content -LiteralPath $marker -Value "source_revision=$revision" -Encoding ASCII
        Write-Host "Planetbase Tweaks updated to $($revision.Substring(0, 7)). Launch normally from Steam."
    }
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
}
