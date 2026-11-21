# No Pester dependency. Real filesystem/archive/build-routing checks with a fake compiler.
# Run with Windows PowerShell 5.1 or pwsh; the fixture never uses the installed game.
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$script:Repository = Split-Path -Parent $PSScriptRoot
. (Join-Path $script:Repository 'scripts/windows-common.ps1')

function Assert-True {
    param([bool]$Condition, [string]$Message)
    if (!$Condition) { throw $Message }
}

function Assert-Throws {
    param([scriptblock]$Action, [string]$Message)
    $caught = $false
    try { & $Action } catch {
        $caught = $true
        if ($_.Exception.Message -notlike "*$Message*") { throw "Unexpected error: $($_.Exception.Message)" }
    }
    if (!$caught) { throw "Expected failure containing: $Message" }
}

function Write-FixtureFile {
    param([string]$Path, [string]$Text)
    $null = New-Item -ItemType Directory -Force -Path (Split-Path -Parent $Path)
    [IO.File]::WriteAllText($Path, $Text)
}

function New-Fixture {
    $script:Fixture = Join-Path ([IO.Path]::GetTempPath()) ('planetbase windows tests ' + [guid]::NewGuid().ToString('N'))
    $script:ProjectDirectory = Join-Path $script:Fixture 'project with spaces'
    $script:Game = Join-Path $script:Fixture 'steam library/steamapps/common/Planetbase'
    $script:Plugin = Join-Path $script:Game 'BepInEx/plugins/PlanetbaseTweaks.dll'
    $script:Marker = Join-Path $script:Game 'BepInEx/.planetbase-tweaks-install'
    $script:Manifest = Join-Path $script:Game 'BepInEx/.planetbase-tweaks-files'
    $script:Package = Join-Path $script:Fixture 'package'
    Write-FixtureFile (Join-Path $script:ProjectDirectory 'src/PlanetbaseTweaks/Plugin.cs') '// fixture'
    Write-FixtureFile (Join-Path $script:ProjectDirectory 'src/PlanetbaseTweaks/Features/NewFeature/Nested.cs') '// nested fixture'
    Write-FixtureFile (Join-Path $script:ProjectDirectory 'tests/Excluded.cs') '// never compile'
    Write-FixtureFile (Join-Path $script:Package 'winhttp.dll') 'fixture proxy'
    Write-FixtureFile (Join-Path $script:Package 'BepInEx/core/BepInEx.dll') 'fixture loader'
    Write-FixtureFile (Join-Path $script:Package 'BepInEx/core/0Harmony.dll') 'fixture harmony'
    Write-FixtureFile (Join-Path $script:Package 'doorstop_config.ini') 'fixture config'
    Write-FixtureFile (Join-Path $script:Package '.doorstop_version') 'fixture doorstop'
    $script:LoaderHash = (Get-FileHash -LiteralPath (Join-Path $script:Package 'BepInEx/core/BepInEx.dll')).Hash
    $script:ProxyHash = (Get-FileHash -LiteralPath (Join-Path $script:Package 'winhttp.dll')).Hash
    $script:Zip = Join-Path $script:Fixture 'fixture.zip'
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory($script:Package, $script:Zip)
    $script:ArchiveHash = (Get-FileHash -LiteralPath $script:Zip).Hash
    $script:Downloads = 0
    $script:Running = $false
    foreach ($name in @('Assembly-CSharp', 'netstandard', 'UnityEngine', 'UnityEngine.CoreModule',
            'UnityEngine.InputLegacyModule', 'UnityEngine.IMGUIModule',
            'UnityEngine.TextRenderingModule', 'UnityEngine.PhysicsModule',
            'UnityEngine.AnimationModule')) {
        Write-FixtureFile (Join-Path $script:Game "Planetbase_Data/Managed/$name.dll") 'fixture game reference'
    }
    $exe = New-Object byte[] 256
    $exe[0] = 0x4d; $exe[1] = 0x5a; $exe[0x3c] = 0x80
    $exe[0x80] = 0x50; $exe[0x81] = 0x45
    $exe[0x84] = 0x4c; $exe[0x85] = 0x01
    [IO.File]::WriteAllBytes((Join-Path $script:Game 'Planetbase.exe'), $exe)
    $script:Compiler = Join-Path $script:Fixture 'fake csc.ps1'
    [IO.File]::WriteAllText($script:Compiler, @'
$lines = [IO.File]::ReadAllLines($args[0].Substring(1))
$outLine = @($lines | Where-Object { $_.StartsWith('/out:') })[0]
$output = $outLine.Substring(6).TrimEnd('"')
[IO.File]::WriteAllLines((Join-Path (Split-Path -Parent $output) 'compiler-input.txt'), $lines)
[IO.File]::WriteAllText($output, 'fixture compiled plugin')
$global:LASTEXITCODE = 0
'@)
}

# Only external dependencies are replaced. Routing, hashes, archives, manifests,
# PE headers, response files, ownership and rollback use the production functions.
function Get-Process {
    param([string]$Name, $ErrorAction)
    if ($script:Running) { [pscustomobject]@{ Name = 'Planetbase' } }
}
function Get-ItemProperty {
    param($LiteralPath, $ErrorAction)
    # The fixture supplies only its temporary STEAM_DIR, never the host registry.
}
function Invoke-WebRequest {
    param([string]$Uri, [string]$OutFile, [switch]$UseBasicParsing)
    Assert-True ($Uri -eq "https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x86_5.4.23.6.zip") 'Wrong loader URL'
    $script:Downloads++
    Copy-Item -LiteralPath $script:Zip -Destination $OutFile
}

function Install-Fixture {
    Invoke-TweaksInstall $script:Game $script:Compiler
}

function Copy-PreexistingLoader {
    Copy-Item -Path (Join-Path $script:Package '*') -Destination $script:Game -Recurse -Force
    # Wildcards omit dotfiles on some hosts; this file is not needed for loader recognition.
}

$cases = [ordered]@{
    'fresh install, nested source discovery, repeated update and uninstall' = {
        Install-Fixture
        Assert-True ((Get-Content -LiteralPath $script:Plugin -Raw) -eq 'fixture compiled plugin') 'Plugin missing'
        Assert-True ((Get-Content -LiteralPath $script:Marker -Raw) -match 'platform=windows') 'Platform record missing'
        Assert-True ((Get-Content -LiteralPath $script:Manifest).Count -eq 5) 'Loader manifest incomplete'
        $build = Join-Path $script:ProjectDirectory 'build/check.dll'
        Invoke-TweaksBuild $script:Game $script:Game $script:Compiler $build
        $argsFile = Get-Content -LiteralPath (Join-Path (Split-Path -Parent $build) 'compiler-input.txt')
        Assert-True (@($argsFile | Where-Object { $_ -like '*.cs"' }).Count -eq 2) 'Wrong source count'
        Assert-True (@($argsFile | Where-Object { $_ -match 'Nested.cs' }).Count -eq 1) 'Nested source omitted'
        Assert-True (@($argsFile | Where-Object { $_ -match 'Excluded.cs' }).Count -eq 0) 'Test compiled'
        Assert-True (@($argsFile | Where-Object { $_ -like '/reference:*' }).Count -eq 11) 'Wrong reference count'
        Install-Fixture
        Assert-True ($script:Downloads -eq 1) 'Update downloaded an existing loader'
        Invoke-TweaksUninstall $script:Game
        Assert-True (!(Test-Path -LiteralPath $script:Plugin)) 'Plugin not removed'
        Assert-True (!(Test-Path -LiteralPath (Join-Path $script:Game 'winhttp.dll'))) 'Owned loader not removed'
        Invoke-TweaksUninstall $script:Game
        Install-Fixture
        Invoke-TweaksUninstall $script:Game
    }
    'preexisting loader survives' = {
        Copy-PreexistingLoader
        Install-Fixture
        Invoke-TweaksUninstall $script:Game
        Assert-True (Test-Path -LiteralPath (Join-Path $script:Game 'winhttp.dll')) 'Preexisting loader deleted'
        Assert-True ($script:Downloads -eq 0) 'Downloaded a preexisting loader'
    }
    'other mods retain loader and deferred ownership' = {
        Install-Fixture
        $other = Join-Path $script:Game 'BepInEx/patchers/OtherMod.dll'
        Write-FixtureFile $other 'keep me'
        Invoke-TweaksUninstall $script:Game
        Assert-True (!(Test-Path -LiteralPath $script:Plugin)) 'Our plugin retained'
        Assert-True (Test-Path -LiteralPath $script:Marker) 'Deferred record removed'
        Assert-True (Test-Path -LiteralPath (Join-Path $script:Game 'winhttp.dll')) 'Shared loader deleted'
        Remove-Item -LiteralPath $other
        Invoke-TweaksUninstall $script:Game
        Assert-True (!(Test-Path -LiteralPath (Join-Path $script:Game 'winhttp.dll'))) 'Deferred loader not removed'
    }
    'modified plugin survives install and uninstall' = {
        Install-Fixture
        Write-FixtureFile $script:Plugin 'modified plugin'
        Assert-Throws { Install-Fixture } 'unrecognized or modified'
        Invoke-TweaksUninstall $script:Game
        Assert-True ((Get-Content -LiteralPath $script:Plugin -Raw) -eq 'modified plugin') 'Modified plugin changed'
        Assert-True (Test-Path -LiteralPath $script:Marker) 'Modified plugin lost its record'
    }
    'unrecorded plugin survives' = {
        Write-FixtureFile $script:Plugin 'unrelated plugin'
        Assert-Throws { Install-Fixture } 'unrecognized or modified'
        Assert-True ($script:Downloads -eq 0) 'Downloaded before checking plugin'
    }
    'modified loader, logs, config and saves survive' = {
        Install-Fixture
        $config = Join-Path $script:Game 'BepInEx/config/player.cfg'
        $log = Join-Path $script:Game 'BepInEx/LogOutput.log'
        $save = Join-Path $script:Game 'Saves/player.sav'
        $doorstop = Join-Path $script:Game 'doorstop_config.ini'
        foreach ($path in @($config, $log, $save, $doorstop)) { Write-FixtureFile $path 'keep me' }
        Invoke-TweaksUninstall $script:Game
        foreach ($path in @($config, $log, $save, $doorstop)) {
            Assert-True ((Get-Content -LiteralPath $path -Raw) -eq 'keep me') "Changed $path"
        }
        Assert-True (Test-Path -LiteralPath $script:Manifest) 'Modified files lost their manifest'
    }
    'different loader is protected' = {
        Copy-PreexistingLoader
        Write-FixtureFile (Join-Path $script:Game 'winhttp.dll') 'different loader'
        Assert-Throws { Install-Fixture } 'different or incomplete'
        Assert-True (!(Test-Path -LiteralPath $script:Plugin)) 'Plugin installed with mismatched loader'
    }
    'incomplete loader is protected' = {
        Write-FixtureFile (Join-Path $script:Game 'BepInEx/core/other.dll') 'keep me'
        Assert-Throws { Install-Fixture } 'incomplete loader'
    }
    'existing root configuration is protected' = {
        Write-FixtureFile (Join-Path $script:Game 'doorstop_config.ini') 'keep me'
        Assert-Throws { Install-Fixture } 'existing doorstop_config.ini'
    }
    'running game blocks install and uninstall' = {
        Install-Fixture
        $script:Running = $true
        Assert-Throws { Install-Fixture } 'Close Planetbase'
        Assert-Throws { Invoke-TweaksUninstall $script:Game } 'Close Planetbase'
        Assert-True (Test-Path -LiteralPath $script:Plugin) 'Running game plugin removed'
    }
    'checksum mismatch changes no game files' = {
        $script:ArchiveHash = '0' * 64
        Assert-Throws { Install-Fixture } 'checksum'
        Assert-True (!(Test-Path -LiteralPath (Join-Path $script:Game 'winhttp.dll'))) 'Bad archive installed'
    }
    'compiler failure changes no installed files' = {
        Install-Fixture
        $before = (Get-FileHash -LiteralPath $script:Plugin).Hash
        Add-Content -LiteralPath $script:Compiler -Value "`n`$global:LASTEXITCODE = 1"
        Assert-Throws { Install-Fixture } 'compilation failed'
        Assert-True ((Get-FileHash -LiteralPath $script:Plugin).Hash -eq $before) 'Failed build changed plugin'
    }
    'fresh compiler failure leaves loader uninstalled' = {
        Add-Content -LiteralPath $script:Compiler -Value "`n`$global:LASTEXITCODE = 1"
        Assert-Throws { Install-Fixture } 'compilation failed'
        Assert-True (!(Test-Path -LiteralPath (Join-Path $script:Game 'winhttp.dll'))) 'Failed build installed loader'
        Assert-True (!(Test-Path -LiteralPath $script:Marker)) 'Failed build created record'
    }
    'missing compiler fails before download' = {
        $script:Compiler = Join-Path $script:Fixture 'missing.exe'
        Assert-Throws { Install-Fixture } 'compiler was not found'
        Assert-True ($script:Downloads -eq 0) 'Downloaded before checking compiler'
    }
    'missing game assembly fails safely' = {
        Remove-Item -LiteralPath (Join-Path $script:Game 'Planetbase_Data/Managed/netstandard.dll')
        Assert-Throws { Install-Fixture } 'Required assembly missing'
        Assert-True (!(Test-Path -LiteralPath (Join-Path $script:Game 'winhttp.dll'))) 'Installed before validating references'
    }
    'x64 game is rejected' = {
        $path = Join-Path $script:Game 'Planetbase.exe'
        $bytes = [IO.File]::ReadAllBytes($path)
        $bytes[0x84] = 0x64; $bytes[0x85] = 0x86
        [IO.File]::WriteAllBytes($path, $bytes)
        Assert-Throws { Install-Fixture } '32-bit Windows game only'
        Assert-True ($script:Downloads -eq 0) 'Downloaded x86 loader for x64 game'
    }
    'cross-platform install record is rejected' = {
        Write-FixtureFile $script:Marker "owned_loader=yes`nowned_override=yes`n"
        Assert-Throws { Install-Fixture } 'another platform'
        Assert-Throws { Invoke-TweaksUninstall $script:Game } 'another platform'
    }
    'invalid manifest cannot delete external files' = {
        Install-Fixture
        $outside = Join-Path $script:Fixture 'precious.txt'
        Write-FixtureFile $outside 'keep me'
        $hash = (Get-FileHash -LiteralPath $outside).Hash
        [IO.File]::WriteAllText($script:Manifest, "$hash  ../precious.txt")
        Assert-Throws { Invoke-TweaksUninstall $script:Game } 'Unexpected loader manifest'
        Assert-True (Test-Path -LiteralPath $script:Plugin) 'Deleted plugin before validating manifest'
        Assert-True ((Get-Content -LiteralPath $outside -Raw) -eq 'keep me') 'External file changed'
    }
    'missing owned manifest blocks update' = {
        Install-Fixture
        Remove-Item -LiteralPath $script:Manifest -Force
        Assert-Throws { Install-Fixture } 'manifest is missing'
    }
    'copy failure rolls back new loader' = {
        # Simulate a deployment failure after the loader has been copied.
        function script:Copy-Item {
            param($LiteralPath, $Path, $Destination, [switch]$Force, [switch]$Recurse)
            if ($Destination -eq $script:Plugin) { throw 'fixture deployment failure' }
            Microsoft.PowerShell.Management\Copy-Item @PSBoundParameters
        }
        try {
            Assert-Throws { Install-Fixture } 'fixture deployment failure'
            Assert-True (!(Test-Path -LiteralPath (Join-Path $script:Game 'winhttp.dll'))) 'Rollback kept new loader'
            Assert-True (!(Test-Path -LiteralPath $script:Marker)) 'Rollback kept install record'
        } finally {
            Remove-Item Function:Copy-Item
        }
    }
    'copy failure restores an existing plugin and record' = {
        Install-Fixture
        $originalPlugin = [IO.File]::ReadAllText($script:Plugin)
        $originalRecord = [IO.File]::ReadAllText($script:Marker)
        $script:FailNextPluginCopy = $true
        function script:Copy-Item {
            param($LiteralPath, $Path, $Destination, [switch]$Force, [switch]$Recurse)
            if ($Destination -eq $script:Plugin -and $script:FailNextPluginCopy) {
                $script:FailNextPluginCopy = $false
                [IO.File]::WriteAllText($Destination, 'fixture partial copy')
                throw 'fixture update failure'
            }
            Microsoft.PowerShell.Management\Copy-Item @PSBoundParameters
        }
        try {
            Assert-Throws { Install-Fixture } 'fixture update failure'
            Assert-True ([IO.File]::ReadAllText($script:Plugin) -eq $originalPlugin) 'Update rollback lost plugin'
            Assert-True ([IO.File]::ReadAllText($script:Marker) -eq $originalRecord) 'Update rollback lost record'
        } finally {
            Remove-Item Function:Copy-Item
        }
    }
    'Steam library discovery and explicit paths' = {
        $previousSteam = $env:STEAM_DIR
        try {
            $env:STEAM_DIR = Join-Path $script:Fixture 'steam root'
            $library = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $script:Game))
            $escaped = $library.Replace('\', '\\')
            Write-FixtureFile (Join-Path $env:STEAM_DIR 'steamapps/libraryfolders.vdf') "`"libraryfolders`"`n{`n `"0`" { `"path`" `"$escaped`" }`n}"
            Assert-True ((Get-GameDirectory '') -eq $script:Game) 'Library discovery failed'
            Assert-True ((Get-GameDirectory $script:Game) -eq $script:Game) 'Explicit path failed'
        } finally {
            $env:STEAM_DIR = $previousSteam
        }
    }
}

foreach ($file in Get-ChildItem -LiteralPath (Join-Path $script:Repository 'scripts') -Filter '*.ps1') {
    $tokens = $null; $parseErrors = $null
    $null = [Management.Automation.Language.Parser]::ParseFile($file.FullName, [ref]$tokens, [ref]$parseErrors)
    if ($parseErrors.Count) { throw ($parseErrors | Out-String) }
}
$passed = 0
foreach ($case in $cases.GetEnumerator()) {
    New-Fixture
    try {
        & $case.Value
        Write-Host "PASS: $($case.Key)"
        $passed++
    } finally {
        Remove-Item -LiteralPath $script:Fixture -Recurse -Force
    }
}
Write-Host "Windows script fixture checks: $passed passed."
