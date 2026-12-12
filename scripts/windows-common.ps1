# Shared by the Windows commands and the isolated PowerShell fixture tests.
# Keep compatible with Windows PowerShell 5.1 (included with Windows 10/11).
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$script:ProjectDirectory = Split-Path -Parent $PSScriptRoot
$script:LoaderVersion = '5.4.23.6'
$script:ArchiveHash = 'a4024dafaca5d3784097e34b3c2921415030c0b461e52f30053ed8914be9622d'
$script:LoaderHash = '780f175821781c14fdc349bf214603b7bab594ac556aecb1f6679b80248133f0'
$script:ProxyHash = 'a7dbf78f320144421fd964ef8d06c18b5b85ae419e7bda563360498f508185bd'

function Assert-Windows {
    if ([Environment]::OSVersion.Platform -ne [PlatformID]::Win32NT) {
        throw 'Use the .sh commands on Linux/Proton. These commands require Windows.'
    }
}

function Assert-GameClosed {
    if (Get-Process -Name Planetbase -ErrorAction SilentlyContinue) {
        throw 'Close Planetbase before installing or uninstalling.'
    }
}

function Test-FileHash {
    param([string]$Path, [string]$Expected)
    return ((Test-Path -LiteralPath $Path -PathType Leaf) -and
        $Expected -match '^[0-9a-fA-F]{64}$' -and
        (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -eq $Expected)
}

function Read-SteamVdfPairs {
    param([string]$Path)
    if (!(Test-Path -LiteralPath $Path -PathType Leaf)) { return }
    # Read quoted key/value pairs, including older numbered library entries.
    # Consume comments separately so commented-out paths cannot become candidates.
    $text = [IO.File]::ReadAllText($Path)
    foreach ($match in [regex]::Matches($text, '//[^\r\n]*|"((?:\\.|[^"\\])*)"\s+"((?:\\.|[^"\\])*)"')) {
        if ($match.Groups[1].Success) {
            [pscustomobject]@{
                Name = $match.Groups[1].Value
                Value = $match.Groups[2].Value.Replace('\\', '\').Replace('\"', '"')
            }
        }
    }
}

function Get-SteamRegistryEntry {
    param([string]$Path)
    if ([Environment]::OSVersion.Platform -eq [PlatformID]::Win32NT) {
        Get-ItemProperty -LiteralPath $Path -ErrorAction SilentlyContinue
    }
}

function Get-SteamRoots {
    # An explicit Steam root limits discovery to that installation and its libraries.
    if ($env:STEAM_DIR) { return $env:STEAM_DIR }
    foreach ($key in @('HKCU:\Software\Valve\Steam',
            'HKLM:\SOFTWARE\Valve\Steam', 'HKLM:\SOFTWARE\WOW6432Node\Valve\Steam')) {
        $entry = Get-SteamRegistryEntry $key
        if ($entry) {
            foreach ($property in @('SteamPath', 'InstallPath', 'SteamExe')) {
                if ($entry.PSObject.Properties[$property] -and $entry.$property) {
                    if ($property -eq 'SteamExe') { Split-Path -Parent $entry.$property }
                    else { $entry.$property }
                }
            }
        }
    }
    foreach ($process in @(Get-Process -Name steam -ErrorAction SilentlyContinue)) {
        if ($process.PSObject.Properties['Path'] -and $process.Path) {
            Split-Path -Parent $process.Path
        }
    }
    foreach ($directory in @(${env:ProgramFiles(x86)}, $env:ProgramFiles, $env:LOCALAPPDATA)) {
        if ($directory) { Join-Path $directory 'Steam' }
    }
}

function Get-UniqueWindowsPaths {
    [CmdletBinding()]
    param([Parameter(ValueFromPipeline = $true)][AllowEmptyString()][string]$Path)
    begin {
        # Select-Object -Unique compares strings case-sensitively. Steam registry,
        # process and library-file routes often spell the same Windows folder
        # differently. Use a PS 5.1-compatible ordinal comparison at every stage.
        $seen = New-Object 'Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
    }
    process {
        if ($Path) {
            $normalized = [IO.Path]::GetFullPath($Path.Replace('\', [IO.Path]::DirectorySeparatorChar))
            $key = $normalized.TrimEnd([char[]]'\/')
            if ($seen.Add($key)) { $normalized }
        }
    }
}

function Get-GameDirectory {
    param([string]$GameDir = $env:PLANETBASE_DIR)
    if ($GameDir) {
        if (!(Test-Path -LiteralPath $GameDir -PathType Container) -or
            !(Test-Path -LiteralPath (Join-Path $GameDir 'Planetbase.exe') -PathType Leaf)) {
            throw "Planetbase.exe was not found in $GameDir."
        }
        $resolved = (Resolve-Path -LiteralPath $GameDir).ProviderPath
        Write-Host "Planetbase folder: $resolved"
        return $resolved
    }

    $steamRoots = @(Get-SteamRoots | Where-Object {
        $_ -and (Test-Path -LiteralPath $_ -PathType Container)
    } | Get-UniqueWindowsPaths)
    $libraries = @($steamRoots)
    foreach ($root in $steamRoots) {
        foreach ($relative in @('steamapps/libraryfolders.vdf', 'config/libraryfolders.vdf')) {
            foreach ($pair in @(Read-SteamVdfPairs (Join-Path $root $relative))) {
                if ($pair.Name -eq 'path' -or
                    ($pair.Name -match '^\d+$' -and [IO.Path]::IsPathRooted($pair.Value))) {
                    $libraries += $pair.Value
                }
            }
        }
    }
    $libraries = @($libraries | Where-Object {
        Test-Path -LiteralPath $_ -PathType Container
    } | Get-UniqueWindowsPaths)
    $registeredGames = @()
    $fallbackGames = @()
    foreach ($library in $libraries) {
        $manifest = Join-Path $library 'steamapps/appmanifest_403190.acf'
        $pairs = @(Read-SteamVdfPairs $manifest)
        $appIds = @($pairs | Where-Object { $_.Name -eq 'appid' })
        if ($appIds.Count -eq 1 -and $appIds[0].Value -eq '403190') {
            foreach ($pair in @($pairs | Where-Object { $_.Name -eq 'installdir' })) {
                # Steam install names belong directly beneath steamapps/common.
                if ($pair.Value -and $pair.Value -notmatch '[/\\:]' -and $pair.Value -notin @('.', '..')) {
                    $registeredGames += Join-Path $library "steamapps/common/$($pair.Value)"
                }
            }
        }
        $fallbackGames += Join-Path $library 'steamapps/common/Planetbase'
    }
    if (!$env:STEAM_DIR) {
        foreach ($key in @(
                'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 403190',
                'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 403190',
                'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 403190')) {
            $entry = Get-SteamRegistryEntry $key
            if ($entry -and $entry.PSObject.Properties['InstallLocation'] -and $entry.InstallLocation) {
                $fallbackGames += $entry.InstallLocation
            }
        }
    }
    $games = @($registeredGames | ForEach-Object {
        if ((Test-Path -LiteralPath $_ -PathType Container) -and
            (Test-Path -LiteralPath (Join-Path $_ 'Planetbase.exe') -PathType Leaf)) {
            (Resolve-Path -LiteralPath $_).ProviderPath
        }
    } | Get-UniqueWindowsPaths)
    if ($games.Count -eq 0) {
        $games = @($fallbackGames | ForEach-Object {
            if ((Test-Path -LiteralPath $_ -PathType Container) -and
                (Test-Path -LiteralPath (Join-Path $_ 'Planetbase.exe') -PathType Leaf)) {
                (Resolve-Path -LiteralPath $_).ProviderPath
            }
        } | Get-UniqueWindowsPaths)
    }
    if ($games.Count -eq 1) {
        Write-Host "Planetbase folder: $($games[0])"
        return $games[0]
    }
    if ($games.Count -gt 1) {
        throw ("More than one Planetbase installation was found:`n" + ($games -join "`n") +
            "`nPass the intended folder to the .cmd command, or set PLANETBASE_DIR.")
    }
    throw 'Planetbase was not found in Steam. Install it through Steam and launch it once, then retry. For a custom Steam setup, set STEAM_DIR; PLANETBASE_DIR or a game-folder argument also works.'
}

function Get-CSharpCompiler {
    param([string]$CompilerPath)
    if (!$CompilerPath) {
        $windowsDirectory = [Environment]::GetFolderPath('Windows')
        if ($windowsDirectory) {
            $CompilerPath = Join-Path $windowsDirectory 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
        }
    }
    if (!$CompilerPath -or !(Test-Path -LiteralPath $CompilerPath -PathType Leaf)) {
        throw 'The .NET Framework 4 C# compiler was not found. Enable/install .NET Framework 4.8, or set CSC_PATH to a compatible csc.exe.'
    }
    return (Resolve-Path -LiteralPath $CompilerPath).ProviderPath
}

function Assert-GameArchitecture {
    param([string]$GameDir)
    $stream = [IO.File]::OpenRead((Join-Path $GameDir 'Planetbase.exe'))
    $reader = New-Object IO.BinaryReader($stream)
    try {
        if ($reader.ReadUInt16() -ne 0x5a4d) { throw 'Planetbase.exe is not a Windows executable.' }
        $stream.Position = 0x3c
        $header = $reader.ReadUInt32()
        $stream.Position = $header
        if ($reader.ReadUInt32() -ne 0x00004550 -or $reader.ReadUInt16() -ne 0x014c) {
            throw 'This installer supports the 32-bit Windows game only; the executable does not match the x86 loader.'
        }
    } finally {
        $reader.Dispose()
    }
}

function Invoke-TweaksBuild {
    param([string]$GameDir, [string]$LoaderDirectory, [string]$CompilerPath, [string]$Output)
    Assert-GameArchitecture $GameDir
    $compiler = Get-CSharpCompiler $CompilerPath
    $references = @(
        (Join-Path $LoaderDirectory 'BepInEx/core/BepInEx.dll'),
        (Join-Path $LoaderDirectory 'BepInEx/core/0Harmony.dll')
    )
    foreach ($name in @('Assembly-CSharp', 'Assembly-CSharp-firstpass', 'netstandard', 'UnityEngine', 'UnityEngine.CoreModule',
            'UnityEngine.InputLegacyModule', 'UnityEngine.IMGUIModule',
            'UnityEngine.TextRenderingModule', 'UnityEngine.PhysicsModule',
            'UnityEngine.AnimationModule', 'UnityEngine.AudioModule')) {
        $references += Join-Path $GameDir "Planetbase_Data/Managed/$name.dll"
    }
    foreach ($reference in $references) {
        if (!(Test-Path -LiteralPath $reference -PathType Leaf)) {
            throw "Required assembly missing: $reference. Install the matching Windows x86 BepInEx 5 loader and check the game files."
        }
    }
    $sources = @(Get-ChildItem -LiteralPath (Join-Path $script:ProjectDirectory 'src/PlanetbaseTweaks') `
        -Recurse -File -Filter '*.cs' | Sort-Object FullName)
    if ($sources.Count -eq 0) { throw 'No runtime C# source files were found.' }
    $null = New-Item -ItemType Directory -Force -Path (Split-Path -Parent $Output)
    $response = [IO.Path]::GetTempFileName()
    try {
        $lines = @('/nologo', '/target:library', '/langversion:5', ('/out:"{0}"' -f $Output))
        $lines += @($references | ForEach-Object { '/reference:"{0}"' -f $_ })
        $lines += @($sources | ForEach-Object { '"{0}"' -f $_.FullName })
        # A response file avoids Windows PowerShell's native argument quoting and length limits.
        [IO.File]::WriteAllLines($response, [string[]]$lines, (New-Object Text.UTF8Encoding($true)))
        & $compiler "@$response" | Out-Host
        if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $Output -PathType Leaf)) {
            throw 'C# compilation failed; the installed plugin was not updated.'
        }
    } finally {
        Remove-Item -LiteralPath $response -Force
    }
    Write-Host "Built $Output"
}

function Get-LoaderPackage {
    param([string]$Destination)
    $archive = Join-Path $Destination 'bepinex.zip'
    $loader = Join-Path $Destination 'loader'
    # Windows PowerShell 5.1 may otherwise negotiate an obsolete TLS version.
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
    $url = "https://github.com/BepInEx/BepInEx/releases/download/v$script:LoaderVersion/BepInEx_win_x86_$script:LoaderVersion.zip"
    Invoke-WebRequest -Uri $url -OutFile $archive -UseBasicParsing
    if (!(Test-FileHash $archive $script:ArchiveHash)) {
        throw 'BepInEx archive checksum did not match; nothing was installed.'
    }
    Expand-Archive -LiteralPath $archive -DestinationPath $loader
    return $loader
}

function Read-InstallRecord {
    param([string]$Path)
    $record = @{}
    if (Test-Path -LiteralPath $Path -PathType Leaf) {
        foreach ($line in [IO.File]::ReadAllLines($Path)) {
            if ($line -match '^([a-z_]+)=(.*)$') { $record[$matches[1]] = $matches[2] }
        }
        if ($record['platform'] -ne 'windows') {
            throw 'The existing install record belongs to another platform. Use that platform''s uninstaller before moving the game, or choose a clean Windows game installation.'
        }
    }
    return $record
}

function Get-OwnedLoaderPath {
    param([string]$GameDir, [string]$Relative)
    # A damaged manifest must never turn uninstall into arbitrary file deletion.
    $normalized = $Relative.Replace('\', '/')
    if ($normalized -match '(^|/)\.\.?(/|$)' -or
        $normalized -notmatch '^(winhttp\.dll|doorstop_config\.ini|\.doorstop_version|changelog\.txt|BepInEx/core/[^/:]+)$') {
        throw "Unexpected loader manifest path: $Relative"
    }
    return Join-Path $GameDir $normalized
}

function Get-LoaderManifest {
    param([string]$LoaderDirectory)
    $root = $LoaderDirectory.TrimEnd([char[]]@('/', '\'))
    return @(Get-ChildItem -LiteralPath $root -Recurse -File -Force | Sort-Object FullName | ForEach-Object {
        $relative = $_.FullName.Substring($root.Length + 1).Replace('\', '/')
        $null = Get-OwnedLoaderPath $root $relative
        '{0}  {1}' -f (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $relative
    })
}

function New-ScratchDirectory {
    $path = Join-Path ([IO.Path]::GetTempPath()) ('planetbase-tweaks-' + [guid]::NewGuid().ToString('N'))
    $null = New-Item -ItemType Directory -Path $path
    return $path
}

function Remove-EmptyLoaderDirectories {
    param([string]$GameDir)
    foreach ($relative in @('BepInEx/core', 'BepInEx/plugins', 'BepInEx/patchers', 'BepInEx')) {
        $path = Join-Path $GameDir $relative
        if ((Test-Path -LiteralPath $path -PathType Container) -and
            @(Get-ChildItem -LiteralPath $path -Force).Count -eq 0) {
            Remove-Item -LiteralPath $path
        }
    }
}

function Invoke-TweaksInstall {
    param([string]$GameDir, [string]$CompilerPath)
    Assert-GameClosed
    $GameDir = Get-GameDirectory $GameDir
    Assert-GameArchitecture $GameDir
    $null = Get-CSharpCompiler $CompilerPath
    $plugin = Join-Path $GameDir 'BepInEx/plugins/PlanetbaseTweaks.dll'
    $marker = Join-Path $GameDir 'BepInEx/.planetbase-tweaks-install'
    $manifest = Join-Path $GameDir 'BepInEx/.planetbase-tweaks-files'
    $record = Read-InstallRecord $marker
    if ((Test-Path -LiteralPath $plugin) -and !(Test-FileHash $plugin $record['plugin_hash'])) {
        throw 'An unrecognized or modified PlanetbaseTweaks.dll is installed; leaving it untouched.'
    }
    $ownedLoader = $record['owned_loader'] -eq 'yes'
    $core = Join-Path $GameDir 'BepInEx/core/BepInEx.dll'
    $proxy = Join-Path $GameDir 'winhttp.dll'
    $hasLoader = (Test-Path -LiteralPath $core) -or (Test-Path -LiteralPath $proxy)
    if ($hasLoader) {
        if (!(Test-FileHash $core $script:LoaderHash) -or !(Test-FileHash $proxy $script:ProxyHash)) {
            throw 'A different or incomplete BepInEx install is present; leaving it untouched.'
        }
        if ($ownedLoader -and !(Test-Path -LiteralPath $manifest -PathType Leaf)) {
            throw 'The owned loader manifest is missing; restore it before updating.'
        }
    } else {
        # Only generated configuration/cache/logs are allowed from a previous removal.
        $bepinex = Join-Path $GameDir 'BepInEx'
        if (Test-Path -LiteralPath $bepinex) {
            $unexpected = @(Get-ChildItem -LiteralPath $bepinex -Force |
                Where-Object { $_.Name -notin @('cache', 'config', 'LogOutput.log') })
            if ($unexpected.Count) { throw 'Found an incomplete loader install; leaving it untouched.' }
        }
        foreach ($name in @('doorstop_config.ini', '.doorstop_version', 'changelog.txt')) {
            if (Test-Path -LiteralPath (Join-Path $GameDir $name)) {
                throw "Found an existing $name; leaving it untouched."
            }
        }
    }

    $scratch = New-ScratchDirectory
    $created = New-Object 'System.Collections.Generic.List[string]'
    $backups = @{}
    try {
        $loaderDirectory = $GameDir
        $loaderManifest = @()
        if (!$hasLoader) {
            $loaderDirectory = Get-LoaderPackage $scratch
            $loaderManifest = @(Get-LoaderManifest $loaderDirectory)
            $ownedLoader = $true
        }
        $built = Join-Path $scratch 'build/PlanetbaseTweaks.dll'
        Invoke-TweaksBuild $GameDir $loaderDirectory $CompilerPath $built
        # Keep the familiar build artifact, but never deploy a stale DLL on build failure.
        $buildOutput = Join-Path $script:ProjectDirectory 'build/PlanetbaseTweaks.dll'
        $null = New-Item -ItemType Directory -Force -Path (Split-Path -Parent $buildOutput)
        Copy-Item -LiteralPath $built -Destination $buildOutput -Force
        Assert-GameClosed

        foreach ($path in @($plugin, $marker, $manifest)) {
            if (Test-Path -LiteralPath $path -PathType Leaf) {
                $backup = Join-Path $scratch ([guid]::NewGuid().ToString('N'))
                Copy-Item -LiteralPath $path -Destination $backup
                $backups[$path] = $backup
            }
        }
        try {
            if (!$hasLoader) {
                foreach ($line in $loaderManifest) {
                    $relative = $line.Substring(66)
                    $target = Get-OwnedLoaderPath $GameDir $relative
                    if (Test-Path -LiteralPath $target) { throw "Refusing to overwrite $target." }
                    $null = New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target)
                    $created.Add($target)
                    Copy-Item -LiteralPath (Join-Path $loaderDirectory $relative) -Destination $target
                }
            }
            $null = New-Item -ItemType Directory -Force -Path (Split-Path -Parent $plugin)
            foreach ($path in @($plugin, $marker, $manifest)) {
                if (!$backups.ContainsKey($path)) { $created.Add($path) }
            }
            Copy-Item -LiteralPath $built -Destination $plugin -Force
            if (!$hasLoader) {
                [IO.File]::WriteAllLines($manifest, [string[]]$loaderManifest)
            }
            $owned = 'no'
            if ($ownedLoader) { $owned = 'yes' }
            [IO.File]::WriteAllLines($marker, [string[]]@(
                'platform=windows', "owned_loader=$owned", 'owned_override=no',
                ('plugin_hash=' + (Get-FileHash -LiteralPath $plugin -Algorithm SHA256).Hash.ToLowerInvariant())
            ))
        } catch {
            foreach ($path in $created) {
                if (Test-Path -LiteralPath $path -PathType Leaf) { Remove-Item -LiteralPath $path -Force }
            }
            foreach ($path in $backups.Keys) {
                Copy-Item -LiteralPath $backups[$path] -Destination $path -Force
            }
            if (!$hasLoader) { Remove-EmptyLoaderDirectories $GameDir }
            throw
        }
    } finally {
        Remove-Item -LiteralPath $scratch -Recurse -Force
    }
    Write-Host 'Planetbase Tweaks installed. Launch Planetbase normally from Steam.'
}

function Invoke-TweaksUninstall {
    param([string]$GameDir)
    Assert-GameClosed
    $GameDir = Get-GameDirectory $GameDir
    $marker = Join-Path $GameDir 'BepInEx/.planetbase-tweaks-install'
    $manifest = Join-Path $GameDir 'BepInEx/.planetbase-tweaks-files'
    if (!(Test-Path -LiteralPath $marker -PathType Leaf)) {
        Write-Host 'No install record found; nothing was removed.'
        return
    }
    $record = Read-InstallRecord $marker
    # Validate the complete manifest before deleting anything.
    $files = @()
    if ($record['owned_loader'] -eq 'yes' -and !(Test-Path -LiteralPath $manifest -PathType Leaf)) {
        throw 'The owned loader manifest is missing; restore it before uninstalling.'
    }
    if ($record['owned_loader'] -eq 'yes' -and (Test-Path -LiteralPath $manifest -PathType Leaf)) {
        $files = @(foreach ($line in [IO.File]::ReadAllLines($manifest)) {
            if ($line -notmatch '^([0-9a-fA-F]{64})  (.+)$') { throw 'Invalid loader manifest; nothing was removed.' }
            [pscustomobject]@{ Hash = $matches[1]; Path = (Get-OwnedLoaderPath $GameDir $matches[2]) }
        })
    }
    $plugin = Join-Path $GameDir 'BepInEx/plugins/PlanetbaseTweaks.dll'
    if (Test-Path -LiteralPath $plugin) {
        if (Test-FileHash $plugin $record['plugin_hash']) { Remove-Item -LiteralPath $plugin -Force }
        else {
            Write-Host 'PlanetbaseTweaks.dll differs from our installed copy; keeping it and its install record.'
            return
        }
    }
    $otherMods = @(foreach ($name in @('plugins', 'patchers')) {
        $directory = Join-Path $GameDir "BepInEx/$name"
        if (Test-Path -LiteralPath $directory) { Get-ChildItem -LiteralPath $directory -Recurse -File -Force }
    })
    if ($otherMods.Count) {
        # Retain ownership so another uninstall can clean up after the other mods are removed.
        Write-Host 'Other BepInEx mods are installed; keeping their loader and the install record.'
        return
    }
    $preserved = $false
    foreach ($entry in $files) {
        if (Test-Path -LiteralPath $entry.Path) {
            if (Test-FileHash $entry.Path $entry.Hash) { Remove-Item -LiteralPath $entry.Path -Force }
            else { $preserved = $true; Write-Host "Keeping modified loader file: $($entry.Path)" }
        }
    }
    if ($preserved) {
        Write-Host 'Modified loader files and their install record were kept.'
        return
    }
    Remove-Item -LiteralPath $marker -Force
    if (Test-Path -LiteralPath $manifest) { Remove-Item -LiteralPath $manifest -Force }
    Remove-EmptyLoaderDirectories $GameDir
    Write-Host 'Planetbase Tweaks removed. Logs, configuration, saves, and unrelated files were kept.'
}
