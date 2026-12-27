# Testing

Read the [testing runbook](../docs/TESTING.md) before creating a runtime
harness. It includes the Proton compilation recipe, startup/loading traps,
safe save and screenshot timing, countdown regression cases, and cleanup.

Keep test code outside `src/PlanetbaseTweaks/`, since all C# files there become
part of the playable plugin.

Use `tests/<FeatureName>/` for feature-specific tests or diagnostic harnesses
when needed. Keep harness source here; put compiled test plugins under
`build/tests/`. Compile them separately with their own BepInEx plugin ID.
Production `install.sh` must install only `build/PlanetbaseTweaks.dll`.

The [large-colony benchmark](Performance/README.md) compares the same saved
camera with distant shadow optimization off and on. It includes daytime,
nighttime, panning, and a 4× cutaway view.

The retained [reinforced robotics harness](ReinforcedRobots/RuntimeChecks.cs)
checks a disposable colony, a full-process reload, and a copied existing save.
Its explicit setup and phases are documented in
[the runbook](../docs/TESTING.md#reinforced-robotics-harness). It is never
installed by the normal scripts.

Run the script integration checks with:

```bash
python3 -m unittest discover -s tests -v
```

Run `bash tests/IntruderRaids/run_checks.sh` to check the raid size limits,
probabilities, recovery periods and saved history. The [raid diagnostic](IntruderRaids/README.md)
also covers the title switch, both ship types, guard deployment, disembarkation
captures and combat after a restart.

Run the focused mining payout and save-state checks with:

```bash
python3 tests/Datacenter/run_checks.py
```

These compile the actual `MiningPayout.cs` with Proton's Mono compiler in a
disposable prefix. They check staggered earnings, one payment per day,
empty days, old/malformed metadata, and pending earnings across separate
processes. Artifacts stay under `build/tests/Datacenter/`. They do not launch
the game, install a plugin, or use the player's prefix or saves; in-game
production, notification, and full-save checks are still required.

The separate [mining runtime diagnostic](Datacenter/RuntimeChecks.cs) is
compiled with `python3 tests/Datacenter/build_runtime.py`. Its protected
scratch setup and four launch phases are documented in the
[daily payout regression procedure](../docs/TESTING.md#daily-mining-payout-regression).
It is never installed by the production scripts.

`test_scripts.py` exercises the real shell scripts in a temporary project with
spaces in its path, a fake Proton compiler/registry, and fixture loader hashes.
It checks recursive source discovery, launching commands from another working
directory, repeated installation, removal, and preservation of modified files
and other mods. It does not require or change the real game installation.
Discovery cases run with an isolated home directory and cover automatic
Steam roots, Flatpak, duplicate symlinks, current/legacy library records,
manifest install names, external libraries, stale paths, ambiguous installs,
invalid overrides, wrong app IDs and manifest traversal.

`test_windows_scripts.py` also runs `windows_scripts.Tests.ps1` when PowerShell
is available (`pwsh`, or `powershell.exe` on Windows); otherwise it reports a
skip. The PowerShell checks can run directly on Windows without Python or Pester:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tests\windows_scripts.Tests.ps1
```

The Windows fixtures exercise the production PowerShell functions with a
temporary project/game, a generated loader ZIP, and a fake C# compiler.
They replace process discovery and HTTP downloads, leaving the filesystem,
archive extraction, hashes, PE checks, response files, ownership, and rollback
logic real. They never use the installed game, player data, registry, or network.
Coverage includes fresh/repeated installs, reinstall after removal, nested
sources, paths with spaces, Steam library/manifest discovery, preexisting loaders,
other mods, modified files, running-game refusal, failed compilation,
archive checksums, incompatible executables, and manifest traversal protection.
These tests do not establish that native Windows compilation, Steam registry
discovery, `.cmd` launching, or gameplay work. Confirm those on Windows.
Registry-root, running-client and app-uninstall discovery routes are exercised
with simulated Windows API results, including native/32-bit HKLM keys and
fallback install locations. Missing Windows drive letters are tested too.
Windows path identity cases cover capitalization, slash direction, trailing
separators, and duplicate manifest or uninstall-registry game paths. Separate
installations must still produce an ambiguity error. VR discovery tests
check that PowerShell stderr reaches the user, with stdout and empty-output
fallbacks, and that explicit game paths and clean JSON are handled.

`test_updates.py` runs both updater implementations against disposable local
Git remotes, with temporary game folders and installer stubs. Windows updater
cases run when PowerShell is available, with Windows process/platform boundaries
replaced. Checks cover first installation, no-change skips, new commits and
updated installers, self-updating scripts, failed-install retries, manual pulls,
missing DLLs, dirty/staged/untracked files, running-game refusal, divergence,
failed fetches, detached checkouts, missing upstreams, and extracted ZIPs.
`test_scripts.py` also connects the Linux updater to the real installer with
fake Proton, checking the ownership receipt and modified-DLL protection.
No updater tests contact GitHub or change the installed game.
Both updaters are also checked with no game-folder override, using Steam metadata
for a library on another drive and a nonstandard game-folder name.
Windows updater checks also cover an unset/blank compiler override, custom
compiler paths containing spaces, and explicit-argument precedence. The fixture
installer rejects an explicitly bound empty compiler so newer PowerShell
argument handling cannot conceal a Windows PowerShell 5.1 forwarding bug.

For future runtime tests, protect existing saves, settings, profile, and
autosaves; use a disposable colony and a dedicated test save. Log actual
assertions, remove any installed diagnostic plugins afterward, and confirm
a regular launch still loads only the intended plugins.

For layout/build changes, check shell syntax, run the real compiler, and
exercise script routing and installation ownership against a temporary
fixture. Gameplay changes additionally need the relevant in-game checks
described in `AGENTS.md`.
