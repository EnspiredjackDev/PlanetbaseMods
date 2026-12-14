# Testing Planetbase Tweaks

Read [AGENTS.md](../AGENTS.md) for install ownership and feature constraints.
Record each run's results and limits in the ignored local plan
(`docs/PLAN.local.md`); historical success does not mean a later change has
been tested.

## Choose the checks that match the change

| Change | Checks |
| --- | --- |
| Documentation only | Check local links and instructions. No build or game launch. |
| Build/install scripts or entry points | Shell syntax, isolated script checks, and real Proton compilation where relevant. Use temporary fixtures for destructive script scenarios. |
| Runtime C# | Real Proton compilation plus the relevant gameplay checks below. |
| HUD | Exercise its visibility and timing states; capture the actual rendered game. |
| Help or feature windows | Check links, contextual help, status text and layout using the [help diagnostic](../tests/Help/README.md). |
| Persistence | Save partial state, fully restart, reload, check old saves and absence of repeated rewards/messages. |

From the workspace:

```bash
for script in build.sh install.sh uninstall.sh update.sh scripts/*.sh; do
    bash -n "$script"
done
python3 -m unittest discover -s tests -v
./build.sh
```

The Python tests use temporary directories and fake Proton. They exercise
script behavior without touching the real game, prefix, or network.
`./build.sh` uses the real Proton compiler but does not install anything.
Once appropriate checks pass, repeat them only for a new change or an
unresolved failure.

## Locate the game and player files

The Linux scripts discover Steam, the game (app ID `403190`), Proton 11.0,
and the compatibility directory. Check the selected library rather than
assuming every directory is under the Steam client. The diagnostic build
examples below default to a Debian Steam layout relative to the current
home; set `STEAM_DIR`, `PLANETBASE_DIR`, `PROTON_DIR`, or `COMPAT_DIR`
as needed for other layouts.

| What | Relative location |
| --- | --- |
| Windows prefix | `pfx` inside the compatibility directory (`steamapps/compatdata/403190`) |
| Player data | `drive_c/users/steamuser/Documents/Planetbase` inside the prefix |
| Game log | `drive_c/users/steamuser/AppData/LocalLow/Madruga Works/Planetbase/Player.log` inside the prefix |
| Loader log | `BepInEx/LogOutput.log` inside the game directory |

## Protect the current session and player data

1. Check for the real game process before installing anything or starting
   a test session:

   ```bash
   ps -C Planetbase.exe -o pid,etime,args
   ```

   If the user already has a game open, preserve it. Finish independent
   work and defer runtime testing until it is closed. Do not kill a user's
   session to run a harness.
2. With the game closed, create a uniquely named scratch directory outside
   the runtime source tree. Back up the entire player `Planetbase` directory,
   including `Saves`, `Settings`, and `Profile`, and record hashes of its
   files. Use the player-data location above.
3. Use a disposable colony. Load copies of existing saves from scratch when
   checking compatibility. Give test saves an explicit absolute scratch
   path, such as `Z:\tmp\<unique-test-directory>\countdown.sav`; do not use
   `SaveData.getSavePath()`, quicksave, or existing numbered slots.
   Autosaves can still touch the normal save directory during a long run,
   which is why the backup includes all saves.
4. Keep a list of test-owned files, installed diagnostic plugins, and any
   deliberately changed configuration. Do not infer ownership from filenames
   alone during cleanup.

Install the playable plugin with `./install.sh`. This updates its ownership
hash; copying `PlanetbaseTweaks.dll` by hand leaves the install record stale.
The game may take a moment to exit after an exit request: wait for the process
and Steam launch wrappers to finish before retrying installation. Respect an
installer's “Close Planetbase” result.

## Build an optional diagnostic plugin

The retained reinforced robotics harness is described below. Put reusable
runtime automation under `tests/<Feature>/`, or use a temporary scratch source.
Keep every diagnostic `.cs` file outside `src/PlanetbaseTweaks/`, where all
C# files are automatically included in the playable plugin.

Give a harness a separate BepInEx GUID and assembly. If it reflects into this
mod, declare `[BepInDependency("local.planetbase.tweaks")]`; otherwise the
harness can load first and `AccessTools.TypeByName` can return null. Its
`PatchAll` call must target the harness's own assembly.

This compile template uses the same compiler and installed assemblies as the
real build. First create a harness source; replace the source argument with
its path. It writes only the chosen build output and does not install it:

```bash
python3 - tests/YourFeature/RuntimeChecks.cs build/tests/RuntimeChecks.dll <<'PY'
from pathlib import Path
import os
import subprocess
import sys

source = Path(sys.argv[1]).resolve(strict=True)
output = Path(sys.argv[2]).resolve()
steam = Path(os.environ.get("STEAM_DIR", Path.home() / ".steam/debian-installation"))
game = Path(os.environ.get("PLANETBASE_DIR", steam / "steamapps/common/Planetbase"))
proton = Path(os.environ.get("PROTON_DIR", steam / "steamapps/common/Proton 11.0"))
compat = Path(os.environ.get("COMPAT_DIR", steam / "steamapps/compatdata/403190"))
compiler = next((proton / "files/share/wine/mono").glob("*/lib/mono/4.5/mcs.exe"))
output.parent.mkdir(parents=True, exist_ok=True)

def windows(path):
    return "Z:" + str(path.resolve()).replace("/", "\\")

references = [game / "BepInEx/core" / name for name in ("BepInEx.dll", "0Harmony.dll")]
references += [game / "Planetbase_Data/Managed" / name for name in (
    "Assembly-CSharp.dll", "netstandard.dll", "UnityEngine.dll",
    "UnityEngine.CoreModule.dll", "UnityEngine.InputLegacyModule.dll",
)]
# Add modules actually used, e.g. UnityEngine.IMGUIModule.dll,
# UnityEngine.TextRenderingModule.dll, or UnityEngine.ScreenCaptureModule.dll.
env = dict(os.environ, STEAM_COMPAT_CLIENT_INSTALL_PATH=str(steam),
           STEAM_COMPAT_DATA_PATH=str(compat))
subprocess.run([
    str(proton / "proton"), "runinprefix", str(compiler), "-target:library",
    "-out:" + windows(output),
    *["-r:" + windows(reference) for reference in references],
    windows(source),
], env=env, check=True)
PY
```

Match any extra runtime references against `scripts/build.sh`. Use this
compiler's supported syntax; do not install a new runtime to compile a test.
The observed Wine FreeType warning did not prevent compilation. Check the
compiler's exit status and actual output instead of treating that warning
as a failed build.

With the game closed, install only this explicitly named diagnostic DLL
alongside the playable plugin. Record its hash for cleanup. Never copy every
DLL from `build/` into `BepInEx/plugins`.

## Harness lifecycle: the traps already found

| Symptom | Cause and working approach |
| --- | --- |
| Harness logs `Awake` and then nothing | `GameManager`'s constructor destroys root GameObjects without the `RootObject` tag, including the normal BepInEx manager. A plugin's `Update()` or coroutine host can disappear. Drive the test through Harmony callbacks. Use the existing `GameBehaviour` as a coroutine host once the game is running. |
| Static plugin reference seems null after startup | Unity's overloaded `== null` / `!= null` regards a destroyed component as null, even while its managed reference remains. Prefer static harness state and logger. If deliberately accessing retained managed state, use `System.Object.ReferenceEquals`; this does not make a destroyed component a valid coroutine host. |
| Reflected mod type is missing in harness `Awake` | Add the BepInEx dependency above so the playable plugin loads first. |
| Colony loading appears stuck after help/nav logs | The loading screen waits for `Input.anyKey` (or a mouse press). `GameStateGame.onStartUpdating` runs only afterward. A diagnostic patch can return true from `Input.get_anyKey` only while `GameManager.mState == GameManager.State.Waiting` and the current state is `GameStateGame`. |
| Automated save raises `ReadPixels ... not inside drawing frame` | `GameStateGame.saveGame` captures a screenshot. Call it after `yield return new WaitForEndOfFrame()` on a game-owned coroutine. Calling it directly from an arbitrary update callback can put the game into its error screen even if the XML was written. |
| Saved Boolean loads as empty text | Vanilla serialization uses attributes, e.g. `<flag value="True" />`. Read its `value` attribute or use the appropriate vanilla deserializer; `InnerText` is empty. Optional mod metadata should tolerate missing or malformed values. |
| Installation says the game is still open after requesting exit | Exit is asynchronous and Steam wrappers can remain briefly. Check current processes, then retry. Do not bypass the installer guard. |
| Assertions pass but there is a native crash dump | Some test exits produced a native dump after `Application quitting` and input shutdown. Record this separately from the completed assertions. The cause has not been established; do not silently classify every dump as either a feature failure or harmless. |

The successful coroutine-host pattern was:

```csharp
UnityEngine.Object.FindObjectOfType<GameBehaviour>().StartCoroutine(RunChecks());
```

Invoke it once from a Harmony callback after loading completes. Keep a
one-shot guard so a per-frame postfix cannot launch multiple test runs.
Use explicit stages and timeouts: title ready, requested colony loaded,
landing complete, test assertions, save written, restart/reload, cleanup.
Emit a clear failure/pass marker and preserve logs before the next launch
overwrites them. Wait for evidence of each stage instead of repeatedly
launching or assuming a fixed sleep means loading finished.

For an Esc regression, the temporary harness intercepted the `KeyCode`
overloads of `Input.GetKeyDown` and `Input.GetKeyUp` for one Escape press and
release during `IntroCinemetic`. This exercised the real intro-skip patches.
Simply clearing the camera cinematic would not test landing completion.

## Gameplay switches

1. Record the current switches. From title Settings, turn off Nuclear Power
   alone. Load a disposable colony with a reactor and Trading Port. Check
   reactor output and cooling are zero, the port still works, and neither
   merchants nor fleet preferences offer uranium or rods. Confirm pause
   Settings has no switches.
2. Turn off all eight. Try Continue and Load Game with a copy containing
   custom buildings, bots, upgrades and stock. Check each affected feature
   appears once before loading. Cancel should leave the same menu open;
   Load anyway should load once without another warning. Check unaffected
   saves skip the prompt. Check build/edit lists, help, patents, manufacturing
   limits, merchant stock (including a saved trader) and F2. Check native
   generators, bots, exercise and telescope alerts still work without bonuses.
3. Save to scratch, exit, verify the switches persisted and compare saved
   progress. Re-enable the features and reload the scratch save. Check the
   warning is gone, the menus and simulation resume and no rewards duplicate.
   Restore the original settings.

## Datacenter cross placement recipe

`ModuleTypeDatacenter` uses the Factory's vanilla `LayoutType.Cross` and
`FlagSnapComponents`. There is no custom placement patch.

1. Load a disposable copy of an existing colony. Check its empty Datacenter
   with actual connections attached, and a second fixture rotated 37 degrees
   with a real corridor. Scan candidate positions through
   `Module.canPlaceComponent`, which modifies the position as well as returning
   validity. Both buildings must offer exactly four unique rack positions,
   one per quadrant, at approximately ±1.70125 on each module-local axis.
2. Use the initialized Edit menu and `GameStateGame.placeComponent` to place
   all four racks in each building. Occupied bays must reject another rack.
   Keep the central + aisle clear and confirm racks fit inside the wall.
3. Save partial mining progress, fully restart, and compare rack IDs,
   positions, counts, and progress. Include a deliberately off-grid legacy
   fixture to verify old racks stay where they were saved.
4. Capture all four racks in a connected Datacenter. Use Edit mode to hide
   its roof. `setRenderTop` sets a fade target; paused simulation may leave
   the roof opaque. A diagnostic can move the camera nearby and call
   `updateTopRender(1f, true)` before capturing a rendered frame.

Protect player data and remove diagnostic plugins as described above. These
placement checks do not replace the full mining/economy regression or manually
exercising physical mouse input.

## Daily mining payout regression

Run `python3 tests/Datacenter/run_checks.py` for the isolated payout ledger
and XML tests, including a write/reload in separate Mono processes. This uses
a scratch Proton prefix and does not establish gameplay integration.

The retained `tests/Datacenter/RuntimeChecks.cs` diagnostic can be compiled
with `python3 tests/Datacenter/build_runtime.py`. After the protected-data
procedure above, install only `build/tests/MiningRuntimeChecks.dll` and a
`MiningRuntimeChecks.path` file containing the absolute Windows path to the
scratch directory. It suppresses autosaves and permits only its explicit
scratch saves. Set `phase.txt` in scratch and use a separate Steam launch
for each phase:

| Phase | Checks |
| --- | --- |
| `new` | Create a disposable colony, exercise Esc, place four racks across two Datacenters, check production pauses and staggered completions, cross day boundaries through running simulation, and save `pending.sav` plus `expected.xml`. Refuses an existing pending save. |
| `reload` | Restore pending coins, exact rack IDs/positions/progress and balance after restart; pay once at the next boundary even with a rack/building disabled, then save `paid.sav` and `paid-expected.xml`. |
| `paid` | Load the post-payment save in another process; check no replay and an empty next-day settlement at faster speed. |
| `old` | Load an untouched existing save copied as `old.sav`, without mining metadata; check native coins, rack count/progress, and no invented earnings or messages. |

Fixture construction and rack-production timesteps are controlled; boundary
crossings use the running game at 1x/4x. The new-colony fixture refreshes the
native population cache after the landing before advancing its clock:
otherwise the game's grace-period check can treat that stale zero count as
game-over. This diagnostic does not automate player mouse input or test
long-term colony logistics. Remove its DLL/path file afterward and complete
the player-file comparison and normal-launch checks below.

With the player's session closed, install normally and use a disposable
colony for these in-game checks:

1. Stagger mining progress on racks in multiple Datacenters. Let them finish
   at different times in one colony day: their progress bars should wrap
   normally while the coin balance and mining notifications wait.
2. Cross the colony day boundary through normal simulation. Expect exactly
   one balance increase and one message for the combined completed cycles.
   Further updates that day must not repeat the payment. A day with no
   completed cycles must produce no mining message.
3. Disable a rack/building and interrupt power: those racks must pause
   production while previously earned coins still settle at day end.
   Check pause and faster simulation speeds.
4. Save with unpaid earnings and partial rack progress. Fully exit, reload,
   and verify both states, no immediate payout/message, and exactly one
   settlement at the next boundary. Repeat after a payment to exclude replay.
5. Load a copied older save without `tweaks-mining-payout`: preserve existing
   rack progress and coins, with no invented pending earnings. Return to
   title and start/load another colony to check that no balance carries over.

## Countdown regression recipe

The relevant code is
[HazardCountdown.cs](../src/PlanetbaseTweaks/Features/HazardCountdown/HazardCountdown.cs).
The original methods are searchable in `reference/il/Assembly-CSharp.il`.

Run controlled cases in a disposable colony, on the game thread:

| Case | Setup / expected result |
| --- | --- |
| No detection | New colony: all three hazards remain unknown. A nearby timer alone must not reveal one. |
| Early warning | Set `mTimeToNextSandstorm` to 301 and call `Sandstorm.update(2f)` with interception guaranteed. The original warning fires, the live timer becomes 299, and the panel shows `04:59` at 1x. |
| Missed detection | Immediately before each controlled call, set `Colony.mDisasterInterceptionChance` to a diagnostic sentinel of `-1f`, then cross 300 or 120. No countdown appears. This out-of-range value is test-only. |
| Late warning only | With no tracked detection, guarantee interception with `1f`, set the timer to 121 and call `update(2f)`. The late warning alone starts a countdown at 119. |
| Pause and speed | Pause through normal `TimeManager` APIs and let several real frames pass: the original hazard timer stays fixed. Run at 2x and verify simulation advances at that speed. Formatting at 4x converts 299 simulation seconds to `01:15`, rounded up. |
| Dismissal | Dismiss the original `Message`; the countdown stays tracked. |
| Actual start | Cross zero through the hazard's real `update`, assert `isInProgress()`, and verify detection is forgotten. Exercise sandstorm, blizzard, and solar flare. |
| Flare delayed at night | Set its timer below zero and time-of-day to 0.6. It stays pending and says “Waiting for morning.” |
| Flare blocked by hazard | Set time-of-day to 0.1 with another disaster active. It says “Waiting for other hazard”; end that hazard and verify the flare actually starts and clears its countdown. |
| Save/reload | Save partial timers and flags, exit fully, restart, and load that scratch save. Assert detection and timer values before significant simulation advances. Assert no warning message was replayed. |
| Old/missing metadata | Load a copy of a pre-countdown save. No invented detection. Missing flags must also clear any previous transient state. |
| Colony lifecycle | Return to title and start/load another colony; warnings must not leak from the previous colony. |
| HUD | Capture one/multiple warnings, red final 30 seconds, pause/current-speed text, and delayed flare text. Confirm the panel hides with windows, cinematics, and Space's hidden UI. |

Each `update` first checks the current planet's corresponding risk. A desert
colony will not normally update a blizzard. For controlled tests, either use
a planet that supports the hazard or temporarily set its risk through
reflection in the disposable colony. Restore temporary risk changes.
Invoking `updateDetection` directly tests the warning hook but does not prove
the whole event update loop works.

Similarly, interception chance can be recalculated by normal colony updates:
set it immediately before a synchronous controlled detection call. These
tests exercise the vanilla warning branch under controlled coverage; they
do not establish that a newly changed telescope building is staffed,
operational, or calculating coverage correctly. Test that separately if
changing telescope behavior.

When testing persistence, use a planet supporting that hazard. Vanilla
deserialization can skip a hazard's timer when its risk is zero. Restored
flags alone are not proof of restored progress. The November 19 run verified
all three flags and specifically the sandstorm's partial timer across restart.

## Reinforced robotics harness

Use phase `stats` for a disposable F2 check without saving. It checks the
locked, bot-only, patent-only and mixed populations on the same window,
plus resource visibility before and after acquiring a fuel rod, removing it
and unlocking each patent. It captures both locked and unlocked grids.

[RuntimeChecks.cs](../tests/ReinforcedRobots/RuntimeChecks.cs) is a separate
BepInEx plugin with a dependency on the playable mod. Back up player files
and close the game before installing it, as above. Use the diagnostic compiler
template with this source and an output named `RuntimeChecks.dll`. Add
`UnityEngine.ScreenCaptureModule.dll` and `UnityEngine.PhysicsModule.dll`
to its assembly references.

Install only that diagnostic DLL beside the playable plugin, with a
`RuntimeChecks.path` text file beside it containing the scratch directory's
absolute Windows path, e.g. `Z:\tmp\planetbase-reinforced-example`.
Both temporary installed files must be removed at the end.

Create `phase.txt` inside that scratch directory, choosing one phase per
full Steam launch:

| Phase | Behavior |
| --- | --- |
| `new` | Start a disposable desert colony and exercise Escape, patent offers/delivery, locked/unlocked edit menus, valid machine placement, production/input consumption, staffing/disable/outage checks, ordinary workshop regression, shared bot limits, real condition/integrity wear, and repair. Save `reinforced.sav` with partial production and write `expected.txt`. |
| `reload` | Load that scratch save in a fresh process. Check reinforcement, condition/integrity, the acquired patent, partial assembly/materials, no extra bots, and no stacked durability bonus. Compare all three roles with ordinary models and check that only reinforced torsos carry guards. Capture timestamped close, distance, running and later images and remain open briefly before exit; this arrangement is not saved. |
| `old` | Load a copy of an existing desert save named `old.sav` inside scratch. Check it loads without granting reinforcement or the new patent. The original player file must remain untouched. |

The harness writes `assertions-<phase>.log`, clearly marks failures/passes,
and requests game exit. Preserve logs before another run overwrites them.
Its fixture buildings are finished through test calls; materials are supplied
directly and an engineer's work interaction is installed for controlled
production. The trader offer check uses vanilla stock generation on an
unregistered test object and delivery through `ProductTech`. These checks do
not automate a player's mouse clicks, physical trader landing/payment, or
long-term colony logistics/balance.

The harness must add a placed component to its parent with
`Construction.addComponent`, matching `GameStateGame.placeComponent`.
Calling `ConstructionComponent.create`/`onBuilt` alone leaves it visible and
operational but absent from the parent's save. Set fixture modules' Y position
to `TerrainGenerator.getFloorHeight()` as the real placement flow does.
Use the game's initialized `GameStateGame.mMenuSystem`, rather than a fresh
uninitialized `GuiMenuSystem`, to exercise edit menus.

Use unique screenshot names when comparing builds or frames: reusing a path
can make a viewer show an older image. Check the file timestamp and inspect
both still and live simulation frames before attributing head/tool movement
to shutdown. Model geometry must follow the actual animation bone, rather
than being parented only to its skinned renderer.

## Trading fleet

See [the fleet test guide](../tests/TradingFleet/README.md) for pure market/save
checks and the separately compiled runtime diagnostic. Its new/reload/old
phases cover production and full trade integration; focused hauling and flight
save/reload phases cover native carrier movement and animation persistence.
Use the same protected-data procedure above. Test outcomes belong in the plan;
the presence of this harness does not establish that a check has run.

## Screenshots and logs

Launch through Steam so the existing options apply:

```bash
steam -applaunch 403190
```

If the Steam command is not on `PATH`, launch from the Steam library.
Preserve the configured launch options and the installer's per-game `winhttp`
override. One tested Linux setup used
`WINEDLLOVERRIDES="mscoree,mshtml=" PROTON_USE_WINED3D=1 %command%`;
do not apply it over an existing working configuration.

Check `BepInEx/LogOutput.log` for plugin count/version and patch errors, then
the prefix's `Player.log` for game states and runtime errors. A plugin load
or `GameStateTitle` establishes startup only. Save copies of the logs before
each restart so earlier assertions remain reviewable.

Capture from inside the game at the end of a rendered frame:

```csharp
yield return new WaitForEndOfFrame();
ScreenCapture.CaptureScreenshot(scratchWindowsPath);
```

Reference `UnityEngine.ScreenCaptureModule.dll` when compiling a harness
using this API. Capture is asynchronous: let subsequent frames run and
check the file before exiting. If desktop captures are black, try a
game-generated capture. Verify that the image shows the intended game state
and HUD before treating it as evidence.

## Finish with a playable installation

1. Preserve the assertion logs, screenshot evidence, and pass/fail markers.
2. Exit only the test-owned session and wait until it has stopped.
3. Remove only the diagnostic DLLs whose ownership you recorded. Remove
   temporary test sources/changes. Useful reusable harness source can remain
   under `tests/` with explicit invocation instructions; it must never be
   installed by the production script.
4. Compare player files with their pre-test hashes. Restore files changed
   by the harness from backup; remove only identified test-created saves
   and autosaves. Preserve unrelated changes and any later user activity.
5. Confirm the installed playable DLL matches its recorded install hash.
   If it needs updating, use `./install.sh`.
6. Launch normally through Steam without the harness. Confirm the intended
   plugin set and `GameStateTitle`, and leave the user's playable setup ready.
7. Update `docs/PLAN.local.md` with actual assertions, visual coverage, unresolved
   failures, save compatibility, and cleanup status. Separate fresh results
   from prior runs and source-based conclusions.
