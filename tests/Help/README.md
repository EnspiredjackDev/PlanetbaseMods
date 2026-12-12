# Help and UI checks

Use the protected-data procedure and diagnostic compiler template in the
[testing runbook](../../docs/TESTING.md). Compile `RuntimeChecks.cs` to
`HelpRuntimeChecks.dll` with the IMGUI and Screen Capture module references.

1. Prepare a scratch directory outside player data. Copy a save there as
   `colony.sav`. It should contain the Nuclear Fission patent, a working
   nuclear plant, a finished oxygen generator, a Sports Terminal, a living
   colonist, a Trading Port and one owned ship.
2. With the game closed, stage `HelpRuntimeChecks.dll` in `BepInEx/plugins`.
   Add a `HelpRuntimeChecks.path` file beside it containing the scratch
   directory's absolute Windows path. Record the two files' hashes.
3. Launch through Steam. The diagnostic loads and pauses the scratch colony,
   blocks saves, checks help registration and invokes the game's actual help
   links and window actions. It also renders two build tooltips using the
   native tooltip method and sets a ship to docked for the voyage capture.
   Check `assertions.log` for `ALL PASS` and inspect
   the game-generated screenshots for clipping, alignment and readability.
4. Once the diagnostic has exited, remove its two files, compare player-data
   hashes and check a regular Steam launch.

The diagnostic exercises callbacks programmatically. It does not simulate
physical pointer input, test new localization or run gameplay balance checks.
