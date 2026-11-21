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

The retained [reinforced robotics harness](ReinforcedRobots/RuntimeChecks.cs)
checks a disposable colony, a full-process reload, and a copied existing save.
Its explicit setup and phases are documented in
[the runbook](../docs/TESTING.md#reinforced-robotics-harness). It is never
installed by the normal scripts. Historical outcomes and limits are recorded
in [the plan](../docs/PLAN.md).

Run the script integration checks with:

```bash
python3 -m unittest discover -s tests -v
```

`test_scripts.py` exercises the real shell scripts in a temporary project with
spaces in its path, a fake Proton compiler/registry, and fixture loader hashes.
It checks recursive source discovery, launching commands from another working
directory, repeated installation, removal, and preservation of modified files
and other mods. It does not require or change the real game installation.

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
sources, paths with spaces, Steam library-file discovery, preexisting loaders,
other mods, modified files, running-game refusal, failed compilation,
archive checksums, incompatible executables, and manifest traversal protection.
These tests do not establish that native Windows compilation, Steam registry
discovery, `.cmd` launching, or gameplay work. Confirm those on Windows.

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

For future runtime tests, protect existing saves, settings, profile, and
autosaves; use a disposable colony and a dedicated test save. Log actual
assertions, remove any installed diagnostic plugins afterward, and confirm
a regular launch still loads only the intended plugins.

For layout/build changes, check shell syntax, run the real compiler, and
exercise script routing and installation ownership against a temporary
fixture. Gameplay changes additionally need the relevant in-game checks
described in `AGENTS.md`.
