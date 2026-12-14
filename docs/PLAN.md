# Planetbase mod plan

## Goal

Maintain a reversible mod setup for small, playable additions to Planetbase,
with Linux/Proton and native Windows installation commands.

## Full removal of gym fixtures (December 14, 2026)

Tweaks 1.13.3 removes the Recovery Pod and Fitness Scanner entirely,
including their type registrations, models, icons and save compatibility
code. Saves that still contain either fixture should be cleaned up in
1.13.2 before updating.

The Proton build and Sports `new` and `reload` checks passed. The game
registry contained neither type; the patent, workouts, personal fitness
and Colony Olympics worked across the disposable save and restart.
Desktop captures showed the reduced edit menu and working Sports Terminal.
Diagnostics were removed, player files matched the backup, and the normal
Steam launch reached the title. No VR gameplay check.
Evidence: `build/evidence/Sports/20261214-removed-fixtures/`.

## Retired gym fixtures (December 14, 2026)

Tweaks 1.13.2 removes the Recovery Pod and Fitness Scanner from Multi-Dome
construction and removes the colony rankings window. Existing fixtures
keep their save IDs and recycle values but no longer draw power or offer
recovery or rankings. Advanced Sports Science still unlocks the Gravity
Training Chamber; personal fitness and the Sports Terminal remain.

The Proton build and Sports `new` and `retired` checks passed. The new
colony verified the locked/unlocked chamber, absent fixtures after buying
the patent, workout gains and the Olympics callback. In a copy of an older
save, both retired fixtures loaded with recycle amounts, and the saved pod
interaction ended on update. Inspected desktop captures of the edit menu
and Sports Terminal; no VR check. Diagnostics were removed, player files
matched the backup, and normal Steam launch reached the title with Tweaks
and VR. Evidence: `build/evidence/Sports/20261214-retired-fixtures/`.

## Weight bench grip (December 13, 2026)

Installed Tweaks 1.13.1. The seated press now uses a bench-only copy of
the tracksuit mesh with curled fingers. Desktop captures showed fingers
over the grips and thumbs underneath at normal and close range. Both
wrists tracked the intended offsets within 1 mm at five points through
a rep. See `build/evidence/Sports/20261213-press/`. No headset check.

Sports `new` passed. One intermediate run crashed on exit after passing;
the final run exited cleanly. Player files matched backup. Removed the
diagnostic and confirmed normal Steam startup to title with Tweaks and VR.

## Trading fleet barter and manifest (December 13, 2026)

1.13.0 keeps returned goods aboard, supports stack unloading and resale,
and replaces new buy orders with weighted barter. Existing orders keep
their original settlement. Export clicks update the draft in place.
The pure fleet checks passed (212,087 assertions plus 38 fresh-process
snapshot assertions). Installed via the regular Linux installer. Two
disposable Steam new/reload pairs passed. The expanded run recorded 509
new and 142 reload passes. Eight consecutive selector callbacks survived
update without a rebuild, navigation completed by the next render, and
two preferences could be toggled. These were native callbacks, not timed
physical mouse clicks. Inspected 3840x2160 captures: the right arrow,
8/30 total, preference marks, individual stacks and Unload all were visible.

One controlled return brought 3 coins, 7 unsold metal, 2 starch, 1 vegetable
and 1 reinforced semiconductor. Unloading starch left the rest aboard;
resale requested only fuel. A separate partial loading fixture restored
its preferences and prior metal after restart; cancellation refunded only
new deliveries. Native hauling and cancellation checks also passed.

Some automated exits still logged a native crash after `Application quitting`;
the final reload exited without that marker. Removed the diagnostic and
verified all 40 player file hashes and the installed plugin hash. A normal
Steam launch reached GameStateTitle with Tweaks 1.13.0 and VR 0.4.3 only.
Evidence: `build/evidence/TradingFleet/barter-q9hN6ObE/`.

## Shadow Distance slider (December 13, 2026)

Installed 1.12.7. Both settings menus share a 30–180 slider with a default
of 90 and an Original endpoint. Below Ultra the slider is disabled and
the main light's original layer distances are restored.

In a disposable paused colony, verified sun and dome shadows at 30, 180,
Original and 90, then High and back to Ultra. The disabled change was
ignored. Inspected the 4K pause menu captures (`build/evidence/ShadowDistance/`).
The diagnostic drove the setting directly, not mouse drags; the title menu
and non-default persistence across restart were not tested. A native crash
occurred on automated exit after all checks passed. Player files matched
the backup. Removed the probe and confirmed normal Steam startup to title
with Tweaks and VR.

## Server Rack detail pass (December 13, 2026)

Installed Tweaks 1.12.6. The five-tray rack now uses one cached mesh and
palette material, with twin roof grilles, tray handles, static indicators,
side vents and rear louvers. No placement, mining or save logic changed.

Checked close and overhead views in a disposable colony and corrected the
roof hiding the fan rims. Four operational racks fit in each of two rooms.
Disable and power-loss pause checks passed. Captures and assertions are in
`build/evidence/ServerRack/` (final run `205027-892`). Save/reload and manual
selection were not retested. The second test hung after input shutdown and
was terminated. Removed the diagnostic, verified all 39 player files unchanged
and confirmed a normal Steam launch reached the title with Tweaks and VR.

## Climbing wall close-up (December 13, 2026)

Installed Tweaks 1.12.5. Smaller tapered holds have a flat toe shelf and
a mounting bolt. Only the climbing foot path changed: shoes sit higher
and pull back before passing the next hold. The Sports `new` checks passed.
Six stepped desktop views showed the soles meeting the shelves rather than
sinking into the blocks (`build/evidence/Sports/20261213-holds/second.jpg`).
The wider capture was black; headset appearance remains unverified.
Both automated exits logged native crashes after passing. Player files
matched backup, diagnostics were removed, and normal Steam startup reached
the title with Tweaks and VR.

## VR loading prompt (December 13, 2026)

Installed Planetbase VR 0.4.3. Colony loading stays centered in the player's
view even if the wrist HUD is hidden. At the native wait-for-input step, a
large, steady prompt calls out the right trigger; the native click/key gate
is unchanged. The panel clears without changing HUD visibility.

Desktop VR preview checks passed for a copied save and a disposable new
colony, including head movement, native clicks outside the prompt, and the
return to normal UI. A rendered capture is in
`build/evidence/VR/20261213-loading-prompt/continue-preview.jpg`. Diagnostic
exits logged native crashes after the checks passed. Player files matched
their backup, the diagnostic was removed, and a regular Steam launch
reached the title with only the playable plugins. Physical headset and
trigger input were not tested.

## VR colony camera handoff (December 12, 2026)

Installed Planetbase VR 0.4.2. VR now takes its starting position and yaw
from the native camera after loading or the landing-camera transition,
rather than holding onto the title or loading camera pose. A disposable
desktop VR preview verified the native camera offset from the landed ship
and the heading toward it with the Esc skip. A copied first-planet colony
also started at its saved camera position and yaw. Player files matched
their backup, the diagnostic was removed, and a regular Steam launch
reached the title with only the playable plugins. The full unskipped
landing and a physical headset were not tested.

## VR flight and wrist defaults (December 12, 2026)

Planetbase VR 0.4.1 defaults to Comfort Mask off, right-controller-directed flight,
and a 0.25 m wrist HUD. The wrist slider and config both allow 0.10-1.20 m.
The wrist toggle and settings both use the name **Comfort Mask**.
Existing saved preferences are preserved. The VR plugin and its diagnostic
compiled under Proton. Planetbase was already running, so the new build
was not installed or tested in-game.

## Reactor art and colony banner (December 12, 2026)

Installed Tweaks 1.12.4. The reactor now has a panelled vessel, finned
exchangers and a bolted radiation-marked lid on the original supports.
Verified an existing reactor in a disposable colony, selected and unselected
at close range and selected at play distance. Recaptured a docked trading
ship on flat terrain for the banner. No changes to saves or simulation.
The baseline diagnostic logged a native crash after quitting. The updated
art run passed, player files matched the backup, and a normal Steam launch
reached the title with only Tweaks and VR after removing the diagnostic.
Construction stages and the full production and hauling suite were not rerun.

## Player documentation (December 12, 2026)

The author confirmed that Planetbase Tweaks, Planetbase VR, and their
scripts work on a native Windows PC.

Both mod pages now include AI disclosure, in-game imagery and ZIP setup.
Detailed Tweaks costs, controls and advanced setup moved to [the player guide](GUIDE.md).
Verified the public main ZIP downloads without sign-in and contains both
mods' sources and scripts. Checked local links, anchors and image crops.
No install or gameplay test was run for these documentation changes.

## Workshop panel spacing (December 12, 2026)

Installed 1.12.3. The Rocket Parts and Reinforced Bot workshops use the native
second storage row instead of overlapping the recipe. Verified both with full
slots, progress and visible controls in a paused disposable colony at 3840x2160.
The Solid Fuel Press, Fuel Rod Processor, Reinforcement Foundry and vanilla Bot
Workshop fit inline (`build/evidence/ProductionPanel/check-20261212-2109.jpg`).
Other resolutions and physical input were not tested. Both diagnostic runs
logged native crashes after quitting; player hashes matched, the diagnostic
was removed and a regular Steam launch reached the title with Tweaks and VR.

## Completed (November 15, 2026)

1. Checked the installed Windows 32-bit Unity/Mono game and its Proton prefix.
2. Loaded a BepInEx 5 Windows x86 plugin through Proton 11.0 with a per-game
   `winhttp` override. The user's Steam launch options were unchanged.
3. Implemented an Esc skip for the new-game colony ship landing. The mod
   advances the normal landing and crew-spawning stages, then returns control
   to gameplay.
4. Tested a new game with Esc: logs confirmed the intro ended and the colony
   ship was done. The disposable auto-start test plugin was removed afterward.
5. Added `install.sh` and `uninstall.sh`, with records for loader files, the
   Proton override, and the plugin so cleanup preserves unrelated changes.
6. Verified uninstall, reinstall, repeated install, and another uninstall and
   reinstall. A normal Steam launch loaded only Planetbase Tweaks and reached
   `GameStateTitle`.

## Datacenter prototype (November 18, 2026)

1. Register a distinct Datacenter in Build Interior, available after a
   Factory. Use the medium Control Center shell for standard door and
   corridor behavior, with a separate Server Rack model and build icon.
2. Make investment and power the tradeoff. A Datacenter costs 12 metal,
   10 bioplastic, and 4 semiconductors. A Server Rack costs 4 metal,
   2 bioplastic, and 5 semiconductors. The Datacenter draws 3 kW, and each
   enabled rack adds 2 kW.
3. Each rack earns 18-22 trade coins after one full running colony day.
   Use a stable daily market rate and the game's saved production bar.
4. Verified on Planetbase 1.4.2 with Proton 11.0. A disposable colony test
   confirmed the Factory unlock and valid placement of two racks. Both
   racks drew 4 kW total in addition to the building. A power outage
   stopped progress, and disabling a rack stopped its progress and power
   draw. The normal trade balance and both partial progress bars survived
   a fresh launch and reload. Across 20 simulated days, payouts used all
   five values from 18 to 22. The Escape skip still worked.
5. Saves that contain a Datacenter must be loaded with the mod installed.
   Recycle the Datacenters and save to a new slot before returning to vanilla.

## Project organization (November 19, 2026)

1. Group runtime code under `src/PlanetbaseTweaks/Features/`, with a small
   `Plugin.cs` entry point. Preserve class names, namespaces, and gameplay logic.
2. Move script implementations into `scripts/`; retain executable root
   `build.sh`, `install.sh`, and `uninstall.sh` commands.
3. Discover runtime C# files recursively so new feature files compile without
   editing a source list. Keep test code outside the runtime source tree.
4. Move this plan into `docs/`, game disassembly into `reference/il/`, and the
   obsolete proof binary into `build/legacy/`. Document placement rules in
   `docs/STRUCTURE.md` and refresh `AGENTS.md`.
5. Validation passed: the real Proton compiler built the reorganized plugin;
   all 16 original class declarations, patch attributes, and bodies match the
   originals. Shell syntax and Markdown links passed. Five isolated script
   integration tests cover paths with spaces, running from another directory,
   recursive source discovery, repeated install/uninstall, loader ownership,
   and protection of modified plugins and unrelated mods.
6. Gameplay was not rerun for this source/layout-only change. The playable
   installation was not replaced; runtime behavior and persistent type names
   are preserved. The compiler emitted its existing Wine FreeType warning
   and completed successfully.

## Telescope hazard countdowns (November 19, 2026)

1. Add a persistent warning panel below the top-left colony stats for
   telescope-detected sandstorms, blizzards, and solar flares. Read the
   existing simulation timer, show minutes/seconds at the current speed,
   freeze while paused, and highlight the final 30 seconds in red.
2. Capture only successful vanilla telescope warnings. Preserve the original
   detection probability, warning messages, event timing, and manual alarm
   controls. Dismissing a notification or losing telescope coverage does not
   discard an already detected warning.
3. Solar flare timers are earliest arrivals: vanilla postpones a due flare
   outside the first quarter of the day or while another disaster is active.
   Show the relevant waiting status until it actually starts.
4. Persist only the detection flag in an optional child of each existing
   hazard save node. Vanilla keeps ownership of event timers. Old saves
   without flags reveal no hazards until the next successful warning;
   loading a flagged save restores the panel without replaying messages.
5. Bump the plugin to 1.3.0 and add the game's IMGUI/text module references
   required by the panel.
6. Real Proton compilation and all five isolated script tests passed.
   A temporary diagnostic plugin exercised the vanilla warning paths in a
   disposable colony with controlled interception probabilities. Missed
   early/late detections remained hidden; both successful warning thresholds
   started a countdown. Dismissing messages retained it. Actual paused and
   2x simulation, countdown formatting, all three event starts, and solar
   delays for night/another active hazard passed.
7. Saved partway through three tracked warnings, fully exited, and launched
   again. All three flags and the sandstorm's partial timer returned without
   replayed messages. Missing metadata cleared stale flags, and a copy of
   the user's existing `save3.sav` loaded without invented warnings.
   The save test caught and corrected the game's attribute-based Boolean
   encoding before final reload validation.
8. A game-generated 3840x2160 screenshot confirmed a readable panel below
   the colony stats with all three warnings, clear of resources and the
   build menu. Other resolutions and language layouts were not visually
   checked. Original saves, settings, and profile matched their backups
   byte-for-byte after testing, with no extra player files.
9. Installed through `./install.sh`, preserving ownership checks and Steam
   options. Removed the diagnostic plugin before the final regular launch.
   That launch loaded only Planetbase Tweaks 1.3.0 and reached
   `GameStateTitle`; the installed DLL matches the installer ownership hash.
   Automated test exits also produced the previously observed native
   shutdown crash dump after `Application quitting`; no managed countdown
   exception was logged. Its cause remains uninvestigated.

## Testing documentation (November 19, 2026)

1. Added [TESTING.md](TESTING.md) as the reusable testing runbook, linked
   from the agent guide, folder structure, and test README.
2. Documented the working diagnostic compiler invocation, plugin load
   dependencies, destroyed BepInEx objects, loading-screen input, end-of-frame
   save/capture requirements, Boolean attributes, and cleanup procedure.
   Added the countdown regression recipe and the limits of controlled
   interception/risk tests.
3. Checked all 10 local Markdown links in the changed documents, shell
   syntax for the runbook's four command examples, and syntax of its embedded
   Python compiler template without executing the examples.
4. Documentation-only follow-up: gameplay tests were not rerun and the
   active game session was left alone.

## F2 resource visibility (December 12, 2026)

1. Installed 1.12.2. F2 filters the five advanced resources before native
   layout, using total stock or the corresponding production patent.
2. Disposable `stats` checks passed for a fresh colony, adding and removing
   one fuel rod without uranium, all four patent unlocks, resource ordering
   and the bot split. Locked and unlocked 3840x2160 captures in
   `build/evidence/ColonyStats/` showed compact four- and five-row grids.
   Other resolutions were not checked.
3. Player files matched backups. Removed the diagnostic and verified normal
   Steam startup to title with Tweaks and the existing VR plugin.

## Reinforced bot stats (December 12, 2026)

1. Installed 1.12.1. F2 keeps the combined bot total and shows normal /
   reinforced counts with labelled tooltips per role when the patent or
   a reinforced bot is present. No production, limit or save changes.
2. The disposable `stats` phase passed locked, bot-only, back to locked,
   patent-only and mixed checks on one window. The 3840x2160 capture
   `build/evidence/ReinforcedRobots/stats-639327059834875552.png` showed
   5 total, 1 / 1 Carriers, 1 / 1 Constructors and 0 / 1 Drillers without
   overlap. Smaller resolutions and physical hover were not checked.
3. Player files matched backups. Removed the diagnostic and confirmed a
   normal Steam launch reached title with Tweaks and the existing VR plugin.

## Reinforced robotics (November 19, 2026)

1. Add an 800-coin base-value Reinforced Robotics trading patent. Gate a
   Reinforcement Foundry in the Factory and a Reinforced Bot Workshop in the
   Robotics Facility behind it. Preserve the original Constructor/Driller
   patent requirements and all original robot specializations.
2. Combine one semiconductor and one metal into one reinforced semiconductor,
   using 180 seconds of engineer work at a 1 kW foundry. Assemble a reinforced
   bot from one metal, one bioplastic, one semiconductor, and one reinforced
   semiconductor, using 630 seconds of work at a 4 kW workshop. Machine
   construction costs are 2/1/1 and 4/2/2 metal/bioplastic/semiconductors.
3. Halve condition and integrity wear for newly assembled reinforced bots.
   Keep normal repair, movement, work, and fatal depletion behavior. Add
   small steel plates and a gold identification stripe to the animated
   torso bone. Preserve each role's original model and colour.
4. Use vanilla production, resource logistics, manufacturing limits, and
   patent persistence. Persist robot identity as optional
   `tweaks-reinforced-robot` metadata; do not multiply saved decay rates.
   Missing metadata leaves existing bots ordinary. Custom content and the
   acquired patent require the mod to load.
5. Plugin 1.4.0 compiled with the real Proton compiler and was installed
   using `./install.sh`. The retained, separately compiled diagnostic under
   `tests/ReinforcedRobots/` completed a disposable colony run covering
   registration/resource indexing, manufacture limits, vanilla trader patent
   stock generation/delivery, menus disabled before the patent and enabled
   afterward, existing Constructor/Driller patent requirements, valid machine
   placement, build costs, 1/4 kW component draw, and 630-second assembly.
6. Controlled engineer work through vanilla `updateProduction` produced
   exactly one reinforced chip from one of each ingredient and assembled
   all three reinforced roles, consuming one of each of the four inputs.
   Disabled, unpowered, and unstaffed workshops paused. The ordinary
   workshop still produced ordinary bots, and reinforced bots respected
   shared role manufacturing limits. Actual bot ticks halved integrity loss;
   actual working updates halved condition loss. Normal repair restored
   condition, and existing bots stayed ordinary.
7. Saved a bot at 64% condition and 73% integrity and an assembly at 37%
   with four stored inputs. A full process exit/restart restored those
   values and the patent, retained exactly three reinforced bots, and
   confirmed the durability bonus did not stack. Recreating a robot model
   added armour once. A copied existing `save3.sav` loaded without granting
   reinforcement or the new patent.
8. Visual testing caught oversized prototype geometry and attachment to the
   renderer instead of its animated torso bone; both were corrected.
   Uniquely named 3840x2160 captures of paused play, live simulation, and
   later play confirmed all three original silhouettes and normal moving
   heads/tools before exit. The final plates use the shared torso bone.
   A comparison contact sheet is retained under
   `build/evidence/ReinforcedRobots/live-sequence-230705.png`.
9. Harness-only setup mistakes were fixed: use the initialized game menu,
   add test components to their parent so they are saved, and do not register
   an uninitialized test trader in the colony. Earlier aborted/failing
   harness runs generated native exit dumps, as previously observed. The
   final new/reload/old logs all reached their pass markers and
   `Application quitting`, with no managed feature exceptions or native
   dump recorded in those preserved final logs.
10. The chosen costs are an initial economy balance: an 800-coin patent,
    extra machines/power, one extra metal and semiconductor per bot, and
    longer staffed assembly in exchange for half wear. Long-term colony
    economy, manually paying a landed trader, and every working task were
    not automated. The tests supply fixture materials/work interactions;
    they do not replace extended player testing. Existing countdown and
    Datacenter logic was preserved; their full historical suites were not
    rerun.
11. Removed the diagnostic DLL and its scratch-path file after checking their
    ownership. All saves, settings, and profile files matched pre-test hashes;
    no restoration or player-save deletion was needed. The installed playable
    DLL matches its recorded installer hash. A regular Steam launch loaded
    only Planetbase Tweaks 1.4.0 and reached `GameStateTitle`; the unfocused
    logo advanced after bringing the game window forward. The game is left
    open at the normal title screen. Fifteen local documentation links passed.

## Datacenter rack grid (November 20, 2026)

1. Enable the game's existing `FlagSnapComponents` on `ModuleTypeDatacenter`
   and release plugin 1.4.1. New racks use vanilla's module-local placement
   grid at 2.1525-unit spacing. Existing racks keep their saved positions.
   No new patches, save fields, costs, power changes, or mining changes.
2. Real Proton compilation and installation through `./install.sh` passed.
   A temporary diagnostic in a disposable colony confirmed the rack Edit
   menu, four valid placements through `GameStateGame.placeComponent`,
   matching row/column spacing in a 37-degree rotated Datacenter, stable
   position within a cell, occupied-cell rejection, negative grid coordinates,
   and outer placement kept inside the dome. The shell has no fixed anchor
   slots overriding the grid. Rack and building power remained 2 and 3 kW,
   vanilla Factory flags stayed unchanged, and Escape completed the landing.
3. Saved four grid racks with 20/30/40/50% mining progress and a fixture
   off-grid rack at 67%. A full exit/restart restored all five IDs, positions,
   and progress values without extra racks or repositioning the off-grid
   fixture. Loading a scratch copy of the existing `save8.sav` confirmed its
   Datacenter uses the grid for new placement without rebuilding it.
4. All three phases reached their pass markers. The old-save test then
   produced a native dump after `Application quitting` and input shutdown,
   matching the previously recorded shutdown symptom; its cause remains
   uninvestigated. New-colony and reload logs had no native dump. Preserved
   assertions and logs are under `build/evidence/DatacenterGrid/`.
5. Captures were rendered but normal roof visibility updates obscured the
   racks, so the captures do not establish a clear visual view of the rows.
   Grid behavior was verified through real placement calls and positions;
   physical mouse input and the full mining/economy suites were not rerun.
6. Removed the temporary diagnostic plugin, path file, and scratch diagnostic
   sources. All 14 player saves/settings/profile files matched their backups,
   with no restoration needed. The installed DLL matches the build and its
   ownership hash. A regular Steam launch loaded only Planetbase Tweaks
   1.4.1 and reached the title.

## Datacenter Factory layout (November 20, 2026)

1. Replace the earlier grid/clearance approach with the Factory's existing
   `LayoutType.Cross` and `FlagSnapComponents`, released as plugin 1.4.3.
   The user reported that the 1.4.2 wall/entrance filter left only three
   usable positions in an irregular L. Remove `DatacenterPlacement` entirely.
   Vanilla now supplies four bays around a central + aisle, with its normal
   wall limits, snapping, collision checks, and cross navigation.
2. Real Proton compilation and ownership-preserving installation passed.
   In a disposable copy of `save8.sav`, scanning actual placement candidates
   found exactly four usable positions in the existing Datacenter with three
   connections and in a fixture rotated 37 degrees with a real corridor.
   Each quadrant accepts one rack through the Edit/placement flow; occupied
   bays reject a fifth rack. Bay centres are approximately ±1.70125 on both
   module-local axes, within vanilla's wall margin.
3. A full process restart restored all nine fixture racks, including one
   legacy off-grid rack, with unchanged IDs, positions, and partial mining
   progress. Rack/building power remains 2/3 kW. Captures before and after
   reload clearly show all four racks and the central aisle in the connected
   Datacenter. Evidence is in `build/evidence/DatacenterCross/`.
4. Both phases passed, then produced the previously observed native shutdown
   dump after `Application quitting` and input shutdown. Its cause remains
   uninvestigated. Physical mouse input and full mining, countdown, and robot
   regression suites were not rerun.
5. Removed the diagnostic DLL/path file and scratch diagnostic sources.
   All 14 player saves/settings/profile files matched their pre-test hashes;
   no restoration was needed. The installed DLL matches the build and its
   recorded ownership hash. Documentation now describes the simple cross
   layout; the earlier custom placement filter is superseded. A regular
   Steam launch loaded only Planetbase Tweaks 1.4.3 and reached the title.

## Native Windows scripts (November 21, 2026)

1. Add root `install.cmd`, `uninstall.cmd`, and `build.cmd` commands backed
   by Windows PowerShell 5.1 scripts. Discover Steam's installation and
   library folders, or accept a game-folder argument / `PLANETBASE_DIR`.
   Compile the same runtime sources with the .NET Framework 4 `csc.exe`,
   with `CSC_PATH` available for an explicit compiler.
2. Keep the pinned BepInEx 5.4.23.6 Windows x86 download and SHA256 verification.
   Reject an incompatible game executable, a different/incomplete loader,
   an unrecognized mod DLL, or another platform's ownership record.
   Stage a fresh loader and complete compilation before touching the game;
   roll back copied files and restore the previous plugin/records if
   deployment fails. Native Windows scripts do not edit Wine overrides or
   Steam launch options.
3. Record installed plugin/loader hashes. Uninstall preserves preexisting
   loaders, other mods, modified files, generated logs/configuration, and
   saves. Retain records when shared/modified loader files remain so cleanup
   can be retried. Validate manifest paths before removing any files.
4. Validation: all five existing Linux script tests and 22 disposable
   PowerShell fixture cases passed under PowerShell 7 on Linux. The fixtures
   exercise real hashes, ZIP extraction, filesystem operations, PE checks,
   compiler response files, Steam library-file discovery, recursive source
   selection, repeat/update/uninstall/reinstall flows, failure handling,
   preservation, and fresh/update rollback. They replace downloads, process/
   registry discovery, and the compiler; they never touch the installed game.
   All shell syntax checks and the real Proton compilation passed.
   The actual pinned loader ZIP was separately downloaded and its checksum
   and manifest layout checked.
5. Native Windows PowerShell 5.1 execution, .NET Framework compilation,
   registry discovery, `.cmd` launching, and game startup remain unverified.
   No gameplay source, plugin version, installed plugin, player data, or
   Steam configuration changed; gameplay testing and a new launch were not
   needed for this addition. README and engineering/test guides now document
   the Windows commands, prerequisites, preservation behavior, and limits.

## Item art and icons (November 21, 2026)

1. Inspect the installed game's native icons and diffuse/normal atlases for
   Control Center consoles, Factory equipment, robot workshops, resource
   crates, and bots. Replace the additions' multicolour 32px icons with
   transparent 64px symbols using vanilla's green menu, cyan patent, and
   teal semiconductor palette. Each reinforced item uses its corresponding
   vanilla symbol with a small shield, rather than sharing one generic icon.
   Datacenter and Server Rack get distinct green server symbols.
2. Keep the rack models, their materials, size, and four-bay placement
   unchanged, following the user's clarification. Keep both reinforced
   machines' existing vanilla models. Reinforced semiconductor crates retain
   the native mesh, teal casing, and normal map, with a small shield stamped
   on a private diffuse-atlas copy instead of the added gold block.
3. Give reinforced robots slimmer ivory shoulder plates and a narrower
   yellow identification band, using actual console atlas swatches and
   their matching normal map. Preserve animated torso attachment and
   role-specific bodies. Costs, production, reinforcement identity, wear,
   persistent type IDs, and save metadata are unchanged.
4. Real Proton compilation and ownership-preserving installation of 1.4.4
   passed. A disposable copy of `save8.sav` loaded. A temporary diagnostic
   exported native/custom icons and model materials, rendered comparisons
   at 96/64/32px in the running game, and captured enlarged ordinary and
   reinforced resource crates. The images confirm the stock palette,
   distinct item symbols, retained crate geometry, and shield stamp.
   Source comparison confirms the entire rack template/material code is
   unchanged. Evidence is under `build/evidence/ArtStyle/`.
5. The subsequent reinforced-robot `new` test never launched: Steam held
   the request at `KickingOtherSession` because Beat Saber was running in
   another session. That session was preserved. Robot production, live
   armour appearance/animation, save/reload regression, native menu clicks,
   and a final regular Steam launch were therefore **not verified** in this
   run. The icon/crate session had already loaded 1.4.4 and passed its
   inspection/capture stages. Its automated exit produced the previously
   observed native shutdown dump after `Application quitting`; no managed
   art exception was logged. This was not investigated as a new crash cause.
6. Removed both temporary diagnostic installations and their path files;
   only `PlanetbaseTweaks.dll` remains in the plugin directory. All 15
   player save/settings/profile files match their pre-test hashes.
   The installed DLL matches the build and recorded ownership hash.
   The playable update is installed; no Steam settings were changed.

## Art guidance for future additions (November 21, 2026)

The user reviewed and approved the 1.4.4 visual treatment. Added a dedicated
art-direction section to `AGENTS.md`, covering native icon shapes/colours,
recognizable upgrade badges, restrained model changes, matching texture/normal
atlases, protected vanilla assets, and in-game comparisons. Linked the current
implementation and icon preview as references, and clarified that the accepted
rack material is not a general recipe for new items. This is documentation
only; no rebuild, installation, or runtime tests were needed. The prior
runtime verification limits remain as recorded above.

## Player trading fleet (November 21, 2026)

1. Released and installed **1.5.0** with Orbital Shipbuilding / Solid Propellant
   patents, Factory rocket-part and fuel production, a separate Trading Port,
   and reusable owned ships. The [feature guide](features/TradingFleet.md) and
   README record costs, recipes and the initial endgame balance pass. The port
   uses the native Starport shell, draws 8 kW, and excludes vanilla arrivals.
2. Ships retain one randomly chosen native large merchant style. Native carriers
   and colonists haul assembly materials, exports and fuel. The 30-unit hold and
   separate 1–6-unit fuel reserve constrain voyages; fuel buys one trading colony
   day per unit. Commission raises sale price while reducing sell-through.
   Optional purchases spend 0/50/100% of proceeds, within remaining hold capacity;
   unsold goods and unspent coins return. No proceeds are credited in orbit.
3. A colony-level fleet record persists while native actors are away. Returning
   ships reserve any available operational custom port, wait if none is free,
   and unload only after landing/door readiness. Native actor factories and
   selectable references preserve local IDs and carrier targets across loading.
   Ship gear, pose and active/queued animation clocks also persist; callbacks
   are not replayed by restoration. Recycling rechecks occupied ports at final
   confirmation. Existing custom saves still require the mod.
4. Real Proton compilation passed, including an explicit **C# 5** build with
   warnings treated as errors. Added the animation module reference to both
   platform build scripts. Five isolated Linux script checks and all **22**
   Windows PowerShell fixture cases passed (portable PowerShell on Linux).
   Native Windows compilation/startup remain unverified. Removed ambiguous null
   constructor calls; the existing Datacenter helper has equivalent behavior.
5. The real market/codec sources passed **208,524** assertions and **38** separate-
   process persistence assertions. Checks cover deterministic quotes, commission
   and duration effects, purchase budgets, capacity/value conservation, stable
   results across stack splits/reordering, subtype/condition/native-durability
   preservation, every fleet phase, duplicate IDs, nonfinite values, atomic
   rejected writes and culture independence. Evidence and source hashes are in
   `build/tests/TradingFleet/run-1i47vj4v/`.
6. Disposable new-colony tests passed native patent delivery and locked/unlocked
   Factory menus; both recipes; rejection of one-metal underpayment; engineer
   work, power/disable pauses, exact inputs/output, costs and actual port draw.
   All six native styles instantiated. Ship orders consumed physical reserved
   crates once, cancellation refunded delivered cargo, assembly paused/resumed,
   native departure worked, and the Esc landing skip still completed. Some
   construction/work/arrival setup was controlled by diagnostics; it was not a
   physical mouse or long-term colony logistics test.
7. A fresh process restored three saved ships in building/loading/trading phases
   with exact IDs, style, seed, progress, manifests, patents, machine inputs and
   balances. A copied existing `save10.sav` loaded without free ships or patents.
   Return tests blocked every custom port while ordinary pads remained available,
   verified waiting without payment/rerolls, then freed a different custom port.
   Native landing returned exactly 18 coins and two unsold crates for that saved
   fixture. A second, explicitly controlled seed case verified positive purchases,
   half-proceeds budgeting, physical imports, closed-door gating and no duplicate
   coins/crates/models across repeated updates.
8. Separate real-time hauling tests observed native pickup, movement, unload and
   consumption: Carrier bots delivered exports/fuel over 7–9 metres, an ordinary
   NPC trader received cargo concurrently, and a disabled port did not starve
   other trade work. Cancellation during pickup released the still-physical crate,
   and native AI recovered it. The final combined run also observed Worker
   colonists completing these jobs. No test calls forced those hauling actions;
   flat fixture sites, a native Airlock prerequisite and scoped power were supplied.
9. A second fresh-process fixture saved four native states: Landing, OpeningDoor,
   ClosingDoor and TakingOff. All restored IDs, model/style, exact pose, animation
   clocks, gear, velocity, state timers, pad targeters, engine emission and navigation
   blockers matched. The four flights completed with exactly two landing and two
   departure callbacks, no load-time callbacks, duplicates or stale reservations.
10. Actual game captures established native fleet-window readability and transparent
    64px/32px icon treatment beside the vanilla sources. Crate comparisons retain
    the native geometry, palette and surface detail with small identification marks.
    Evidence is under `build/evidence/TradingFleet/`. Full manual mouse workflows,
    every ship style/camera angle, detailed machine-trim inspection, and long-term
    profitability/throughput balance remain player-validation areas. The complete
    old countdown, Datacenter and reinforced-bot regression suites were not rerun.
11. The final combined **reload** run, focused **hauling**, and **flight-save /
    flight-reload** phases all passed. Earlier harness failures were corrected:
    a wrong prerequisite API, unsuitable terrain/cache samples, a missing vanilla
    Airlock category, a too-large artificial flight timestep, and an overstrict
    bot-only observer that rejected legitimate human hauling. These are retained
    as diagnostic lessons rather than silently counted as gameplay passes.
12. Removed the explicitly tracked diagnostic DLL/path file. All **16** player
    save/settings/profile files matched their pre-test hashes without restoration;
    no unexpected files were created there. Only `PlanetbaseTweaks.dll` remains
    installed, and its hash matches both the build and ownership record. Automated
    exits again produced native dumps after `Application quitting`; one earlier
    test process stalled after shutdown and was terminated. The pre-existing native
    shutdown issue was not diagnosed as a new mod failure.

A final regular Steam launch loaded only Planetbase Tweaks **1.5.0**, reached
`GameStateTitle`, and logged no managed exception. The game is left at the title
screen ready for normal play. Player-file and installed ownership hashes were
checked again after that launch.

## Git update commands (November 21, 2026)

1. Add `update.sh` for Linux/Proton and `update.cmd` for Windows, with
   implementations under `scripts/`. Require a clean Git clone, a branch
   with an upstream, and a closed game; pull with fast-forward only and
   leave merging/stashing to the user.
2. Build and replace the plugin through the existing ownership-preserving
   installer. Record the successfully installed Git revision alongside its
   DLL hash. The first run synchronizes the installation; matching later
   runs skip rebuilding. A manual pull, missing DLL, ordinary manual install,
   or failed installation is handled on the next invocation. Newly pulled
   installer code runs immediately, and installation failure never marks
   the new revision as installed.
3. Validation: 27 Python integration tests passed, including 20 updater cases
   across Bash and portable PowerShell, six Linux script/ownership cases,
   and the existing Windows suite containing 22 fixture cases. Local Git
   remotes exercise pulls, self-updates, retries, no-op updates, dirty/staged/
   untracked files, running-game refusal, divergence, failed fetches, missing
   upstreams, detached checkouts, ZIP folders and manual pulls. A separate
   Linux case connects the updater to the real installer with fake Proton
   and verifies ownership hashes and modified-plugin protection. Shell syntax
   checks passed.
4. All tests use disposable repositories and game folders. No gameplay code,
   installed mod, player data, Steam options, or Proton registry changed.
   Native Windows PowerShell 5.1 / `.cmd` execution and installation on Windows
   remain unverified; gameplay tests and a fresh game launch were not needed.

## Daily combined mining payouts (November 21, 2026)

1. Version **1.5.1** queues completed mining cycles from all Server Racks
   and pays their combined earnings once when the colony day advances,
   with one notification. Empty days produce no message. Each rack retains
   its existing powered-day progress, deterministic 18–22-coin rate, and
   disabled/power-outage behavior.
2. Persist the pending coins and settlement day in optional
   `tweaks-mining-payout` colony metadata. Older saves initialize an empty
   ledger; loading does not pay immediately or replay a previous payment.
   New colonies, load, and game-state destruction replace the ledger.
3. The real Proton compiler built the complete plugin successfully.
   Isolated tests using the actual ledger source passed **137 assertions**
   plus **4** fresh-process reload assertions, covering staggered earnings,
   empty/skipped days, duplicate-payment prevention, save replacement,
   unrelated metadata, French culture, old saves and malformed data.
   Evidence is in `build/tests/Datacenter/run-wckyzlp8/`.
4. Installed through `./install.sh` after the user closed Planetbase.
   All four protected runtime phases passed **86 assertions** in total.
   Four racks in two Datacenters completed at staggered times without
   paying or notifying mid-day, then running simulation paid **88 coins**
   once at the next day boundary. Disabled racks/buildings, power outages
   and zero timesteps paused production. An empty day at 4x paid nothing
   and produced no mining message.
5. A full pending colony save restored exact rack IDs, positions, partial
   progress, **88** paid coins and **40** unpaid coins in another process.
   Those 40 coins paid once at the next boundary despite disabled
   equipment. A third process loaded the post-payment save without replay,
   and the next empty day at 4x stayed empty. A copy of existing `save13.sav`
   loaded without mining metadata, retaining its **444** coins and all
   three rack progress bars. Returning to title cleared a controlled
   pending-balance sentinel, checking colony lifecycle reset.
6. Inspected a rendered game capture showing the **88-coin HUD balance**
   and a single **“Crypto mining: +88 coins”** notification. Full captures
   and readable previews are in `build/evidence/MiningPayout/`; runtime
   assertions, results, logs and source hashes are in
   `build/tests/Datacenter/runtime-wf0bww8h/`. Fixtures bypass construction
   costs and control production timesteps; day boundaries use actual
   running simulation. This is not a physical mouse or long-term balance
   test, and unrelated feature suites were not rerun.
7. Early diagnostic failures were corrected in the harness: jumping the
   new colony's clock ahead before its population cache refreshed triggered
   native game-over; Wine also reused a process ID, so restart checks now
   include process start time. Final new/reload/paid/old runs all passed.
   Test exits again produced the previously observed native shutdown dumps
   after `Application quitting`; their cause remains uninvestigated.
8. Removed only the recorded diagnostic DLL/path file. All **19** player
   saves/settings/profile files matched their backups with no restoration
   or extra files. The installed/build DLL hashes match the ownership
   record. A final regular Steam launch loaded only Planetbase Tweaks
   **1.5.1**, reached `GameStateTitle`, and logged no managed exceptions.
   The game is left at the title screen, ready for play. Steam configuration
   was preserved, and player-file hashes still match after that launch.

## Nuclear power (November 22, 2026)

1. Implemented **1.6.0** with a 500-coin Nuclear Fission patent, a
   Driller-only Uranium Mine, a Fuel Rod Processor in the Processing Plant,
   and a Nuclear Power Plant. The [feature guide](features/NuclearPower.md)
   and README record construction costs, 600-second mining work, the exact
   one-uranium/one-metal recipe, and 360-second engineer fabrication.
2. Healthy reactors supply 100 kW and demand 10 water units. A physical rod
   supplies three full-power colony days; a native integral fuel hatch
   holds one reserve rod. Native hauling supplies the hatch even in a
   blackout. Low condition halves power and burn, and cooling loss or
   critical damage stops both output and burn. Native spares maintenance
   repairs the plant. Cooling demand persists through water failure so the
   grid can recover without repeatedly switching the plant on and off.
3. Active fuel persists separately in optional module metadata. Native
   saves retain the reserve crate, hatch ID, processor inputs/progress and
   mine progress. Invalid/missing fuel metadata grants no energy. Native
   recycling refunds intact reserve fuel and discards the used active rod;
   the hatch cannot be recycled independently. Nuclear module costs return
   copies because native recycling mutates its returned cost table.
4. Real Proton compilation passed, including C# 5 with warnings treated as
   errors. Protected runtime phases verified patent
   delivery and native locked/unlocked menus, processor layout placement,
   exact costs/draws, human exclusion from uranium mine search/work,
   Driller output of uranium without ore, normal human ore-mine search,
   production pauses and exact input/output consumption, reactor exhaustion,
   disabled/cooling/condition pauses, derating and native wear/repair.
   The Esc landing skip completed with crew throughout new-colony phases.
5. A fresh process restored exact IDs, active fuel, reserve, patent, inputs
   and partial mine/processor progress with no duplicate rods or fuel refill.
   Real connected grids shut reactors down on water shortage and restarted
   them when extraction returned; repeated shortage updates preserved fuel.
   Tests also rejected missing, negative, excessive, nonnumeric and nonfinite
   fuel metadata. An untouched copied existing `save15.sav` loaded without
   a free reactor or patent.
6. Running native AI picked up a rod, carried it over four metres and
   delivered it to a blackout reactor; arrival consumed it once. A
   Constructor bot hauled a real spare and consumed it when the native
   repair finished. Native flat-ground reactor placement and mountain
   uranium placement passed; the mine rejected flat ground and built with
   normal exterior connections/navigation.
7. Rendered comparisons established transparent 64px/32px/dimmed icons,
   a muted green mine with a radiation roof sign, marked native crates,
   processor safety plates, and a shorter opaque reactor containment vessel
   with paired heat exchangers. Reactor fuel/status text fits the native
   selection panel. Corrected the native alternate-mesh cache so selection
   outlines match the modified vessel. Visual evidence is under
   `build/evidence/NuclearPower/`; detailed runs are under
   `build/tests/nuclear-4tqomnun/`.
8. Early failures exposed one runtime integration issue (an empty production
   list on the hatch; fixed by keeping it null and only overriding its
   transformer classification) and diagnostic mistakes: edit-menu state,
   unlinked placement/repair fixtures, ending repair observation before
   spare consumption, a nullable diagnostic target, and double translation
   of art-fixture components. Failed attempts remain in the evidence;
   they are not counted as passed behavior.
9. Costs, cooling and fuel efficiency are an initial endgame balance pass.
   Diagnostics bypass construction payments and control production steps;
   logistics checks use actual AI movement. Full manual mouse workflows,
   sustained self-supporting colony operation, all planets, and long-term
   fuel/spares economics remain player-validation areas. Unrelated countdown,
   fleet and reinforced-bot suites were not rerun. Native Windows gameplay
   remains unverified. Some diagnostic exits again produced native shutdown
   dumps after `Application quitting`; that existing issue is undiagnosed.
10. Removed the recorded diagnostic DLL/path file. All **21** player
    save/settings/profile files matched their backups with no restoration
    or additional files. The installed/build DLL hashes match the installer
    ownership record. A regular Steam launch loaded only Planetbase Tweaks
    **1.6.0**, reached `GameStateTitle`, and logged no managed exceptions.
    The game is left at the title screen ready for normal play. Steam options
    and the Proton configuration were preserved. Documentation links and
    `git diff --check` passed.

## Reinforcement Foundry empty-input investigation (November 22, 2026)

1. Read-only inspection of the latest player save, `save15.sav`, found two
   enabled Reinforcement Foundries (IDs 16949 and 16950), each with an empty
   two-slot container and zero production progress. Its manufacturing limit
   for `ReinforcedSemiconductors` is **0**; rocket parts and solid rocket
   fuel also have zero limits.
2. Source and native IL inspection confirm the foundry registers the intended
   one-semiconductor/one-metal recipe and qualifies for native transformer
   hauling. Native hauling rejects production at its manufacturing limit,
   which explains the empty inputs in that saved state. Raising the reinforced
   semiconductor limit in Manufacturing Limits permits hauling again.
3. Identified an older-save compatibility gap: native resource-limit loading
   reads missing entries as zero, replacing the constructor's unlimited
   default. This can disable newly added manufactured resources when loading
   a save from before their introduction. Unlike resource limits, native bot
   limits explicitly skip missing entries. A future migration should default
   missing custom-resource entries while preserving explicitly saved limits,
   including intentional zeroes.
4. The active game was preserved. Logs show only Tweaks 1.6.0 loaded without
   managed patch exceptions. No gameplay code, installation or player saves
   were changed, and resumed hauling after changing the limit has not been
   observed in-game.

## Twin Airlock (November 22, 2026)

1. Version 1.7.0 adds **Build Interior → Twin Airlock**, with two independent
   chambers and a central pressure bulkhead. It is a separate building choice,
   available without a patent. Cost is **3 metal and 3 bioplastic**, exactly
   two more of each than the native size-0 Airlock. Power and cycle timing
   remain the same as the original; existing Airlocks stay unchanged.
2. Preserve native entry/exit interactions, suit/location changes, oxygen
   consumption, hauling and queueing. Scoped patches admit one occupant to
   each chamber and assign separate walking points. A third person waits;
   completion or cancellation frees only that person's lane. Optional
   `tweaks-airlock-lane` metadata saves the booking alongside native interaction
   stages, progress and targets. `ModuleTypeTwinAirlock` is a persistent type ID.
3. Art uses a single native airlock shell — not two joined shells — with half
   width door pairs inside the native openings and one corridor connection.
   See the November 28 section below for the current interior and walk points.
   The 64px transparent green icon pairs the native Airlock symbol. Door poses
   follow simulation progress, including pause and restoration after loading.
4. Real Proton compilation and protected disposable-colony diagnostics passed:
   native build-menu availability, flat-ground placement, corridor connection,
   exact/repeated costs, unchanged ordinary-airlock cost/power, same-direction
   and opposite-direction concurrency, queue progression, cancellation,
   disabled gating and blackout handling. The ordinary Airlock still admitted
   only one person. Native AI created both hauling interactions; the running
   simulation completed both trips with metal crates preserved.
5. A fresh process restored two mid-cycle occupants plus one waiting person:
   exact IDs, lane bookings, stages, timers, positions, targets and suit states
   matched. Both cycles and the queue completed. Independent inner-door poses
   were checked after reload. A disposable copy of the existing `save3.sav`
   loaded without creating free Twin Airlocks. The new-colony checks also
   exercised the Esc landing skip.
6. Rendered checks cover the connected building, both chambers and divider,
   occupied/open/closed doors, roof cutaway, close and normal play distances,
   and native versus twin icons at 64/32px with enabled/disabled appearances.
   Iteration caught native animation clips resetting the other door, corridor
   clipping/removing the divider, and native roof tags needing a merged pair;
   the finished build passed the corresponding runtime assertions.
   Material-comparison captures use controlled neutral fixture tint; warning
   tint was also visible in the running fixture.
7. Evidence and assertions are retained under `build/evidence/TwinAirlock/`;
   the reusable diagnostic lives under `tests/TwinAirlock/`. Physical mouse
   input, long-term colony traffic and native Windows gameplay were not tested.
   Other feature regression suites were not rerun. Some diagnostic exits
   produced the previously observed native shutdown dump; its cause remains
   uninvestigated, separately from completed gameplay assertions.
8. Installed through `./install.sh`; the final DLL hash matches its ownership
   record and build output. Removed the diagnostic DLL/path marker. All player
   saves, settings and profile files matched their pre-test hashes, so no
   restoration was needed. A normal Steam launch loaded only Planetbase Tweaks
   1.7.0 and reached `GameStateTitle`; the playable session is left at the title.

## Twin Airlock model and walk points (November 28, 2026)

1. Version 1.7.1 rebuilds the Twin Airlock model at the user's request (see
   the November 29 section below for the follow-up construction-site fix): the
   previous two squashed shells and free-standing wall read as two Airlocks
   pushed together. The finished building is **one** native airlock shell with
   two door pairs, a native door frame per lane and one framed interior
   bulkhead, so it reads as a single purpose-built airlock.
2. `TwinAirlockArt.Create` instantiates one shell from
   `ModuleTypeAirlock.createModel`. Native door and frame nodes are kept as
   animation samples but their renderers are disabled; each lane gets
   half-width `outer_door` clones (scale 0.47 at x ±0.53), half-width
   `inner_door01/02` clones (scale 0.5 at x ±0.66) and a half-width
   `inner_door_frame` clone. Lane points are entry x ±0.45 (z 4.62), change
   x ±0.66 (z 2.12), decompression x ±0.66 (z −1.29) and exit x ±0.53
   (z −5.5).
3. The bulkhead spans z 0.30 to −2.30 (the native exterior glass door mesh is
   centred at z −2.758, so the wall stops clear of it), is 0.30 thick, and is
   capped at y 2.62 to match the native inner door frame height of 2.64. A
   base skirt, top rail and four posts stand 0.03 proud. Panel and trim UVs
   come from the shell's own `MaterialAirlockOpaque` atlas: an ivory faceted
   patch for the panels and the painted orange structure patch for the
   framing. Custom meshes get explicit outward normals; winding alone left
   faces lit from inside.
4. Two traps were found by measurement rather than inspection. Native clips
   key the renderers of the parts they animate, so hiding the native doors
   once is not enough: `TwinAirlockArt.HideNativeParts` runs again after every
   `Animation.Sample`. And the colony colour is a `MaterialPropertyBlock`
   colour applied by `GameObjectExtensions.setColorPropertyRecursive` to
   renderers on layer mask 0x403800 (layers 11, 12, 13 and 22), so added
   renderers must use layer 11 or they keep the untinted atlas and render
   dark. A `DomeStatic` bounds proxy keeps native repair/grid use working with
   the shell retagged `DomeOpaque` for cutaway.
5. Walk points fix the reported clipping: the old chamber points sat near the
   two former shell centres (x ±2.05), outside a corridor's width, so people
   finished their cycle inside the connection wall. Lane points now stay
   within x ±0.7, stay on their own side, and tighten toward the centreline at
   the corridor mouth. Both are asserted in the runtime diagnostic.
6. Verified with the protected Proton harness. `new` passed 54 assertions
   (build menu, placement, cost, power, concurrency, queueing, cancellation,
   blackout, native AI hauling, running journeys, model parts, lane points)
   and wrote a fresh `airlock.sav`; `reload` passed in a fresh process with
   lanes, stages, timers, positions and targets restored, and the bulkhead
   tinted with the module colour; `art` passed the cutaway, roof and icon
   captures. Captures are kept in `build/evidence/TwinAirlock/`. The
   diagnostic DLL and path marker were removed afterwards, all 22 player files
   matched their pre-test hashes, and a normal Steam launch loaded only
   Planetbase Tweaks 1.7.1 and reached `GameStateTitle`.
7. Limits: the rendered inspection was done in the disposable fixture with
   neutral tint, not by walking a person through a connection in a real
   colony, so the clipping fix is established by point geometry and assertions
   rather than by watching a character. Physical mouse input, long-term colony
   traffic, other feature suites and native Windows gameplay were not rerun.
   Diagnostic exits again produced the known native shutdown dump.

## Twin Airlock interior doors (December 12, 2026)

Version 1.11.4 mirrors half-width native travel by leaf rather than moving
both panels in the lane's direction. The centre-facing panel narrows into
the shared jamb to avoid crossing into the neighbouring doorway. Exterior
doors, cycle timing and saves are unchanged.

Built and installed with Proton. The `art` phase passed: sampled opening
poses showed both seams widening symmetrically, the other lane stationary,
and both leaves returning to the seam on closing. Inspected the interior
captures (`build/evidence/TwinAirlock/split-204330-726.jpg`). The `reload`
phase restored two occupants and cleared the queue. The full new-colony
suite was not rerun. Player files matched the backup, diagnostics were
removed and normal Steam startup reached the title.

## Twin Airlock roof (December 12, 2026)

Version 1.11.3 keeps the regular Airlock's `DomeStatic` shell instead of
registering it for cutaway and creating a separate bounds proxy. No save
changes are needed. Built and installed with Proton. The `art` diagnostic
loaded a copied colony and verified both shell meshes stayed visible with
Show Tops off and on. Close and play-distance captures showed the intact
roof (`build/evidence/TwinAirlock/roof-20261212-203955.jpg`). The diagnostic
drove rendering directly; manual menu input and the full construction and
traffic suites were not rerun. Player files matched the backup. Removed the
diagnostic and confirmed normal Steam startup reached the title.

## Twin Airlock construction site (November 29, 2026)

1. Reported bug: a freshly placed Twin Airlock was invisible until it finished
   building, so the player could not see the site or connect a corridor to it.
   Version 1.7.2 fixes it.
2. Cause: `Construction.onPlaced` calls `hideAllButFloors`, which walks only
   the model's **direct** children and hides every one that is not tagged
   `DomeFloor`. `initBuildtasks`/`addBuildTask` likewise only accept tagged
   objects whose parent is `mModel`. The previous model put the native shell
   under a wrapper object, so every part — including the floor — was hidden and
   nothing reappeared until `onBuilt` ran `setVisibleRecursive(mModel, true)`.
3. Fix: the native shell is the model root again. `airlock_floor` stays a
   direct child tagged `DomeFloor`, so the placed site shows the same dark
   foundation slab as a vanilla Airlock, and `airlock_base` (`DomeBase`),
   `airlock_opaque` (`DomeOpaque`) and `airlock_translucent`
   (`DomeStaticTranslucent`) are direct children, so the three native build
   tasks animate the shell rising into place. The hidden `DomeStatic` bounds
   proxy now sits under a `Native bounds` container so it is not offered as a
   build task.
4. Related defect found while testing: `onBuilt`'s `setVisibleRecursive` also
   re-enabled the native full-width doors and door frame that the lane visuals
   replace, so they returned once construction finished until an interaction
   re-hid them. Their `MeshFilter.sharedMesh` is now cleared permanently and
   the transforms remain as animation samples. The native exterior door is also
   tagged `DomeStaticTranslucent` in 1.4.2 (not `DomeTranslucent`), so its tag
   is cleared to keep it out of lookups that belong to the dome glass.
5. Verified with the protected Proton harness. The `new` phase passed 78
   assertions, including new construction checks: the floor is a direct child
   tagged `DomeFloor` and stays visible after `onUserPlaced`, the rest of the
   shell is hidden, the three tagged build parts are direct children, exactly
   three build tasks are created, the native doors are not drawn while placing,
   and they stay hidden after `onBuilt` while the divider and lane doors are
   revealed. `reload` passed in a fresh process, and the `art` phase captured a
   newly placed Twin Airlock beside a newly placed vanilla Airlock for
   comparison: both show the same foundation slab.
6. No save migration is needed. The model is rebuilt from the module type when
   a colony loads, so a Twin Airlock that was left half-built while invisible
   becomes visible again on load.
7. Limits: the visual checks ran in the disposable fixture. A real colony build
   with workers hauling materials and the staged rise animation playing was not
   watched end to end, and physical mouse placement/dragging was not automated.
   Diagnostic DLL and path marker were removed, all player files matched their
   pre-test hashes, and a normal Steam launch loaded only Planetbase Tweaks
   1.7.2 and reached `GameStateTitle`. Evidence is in
   `build/evidence/TwinAirlock/2026-11-29-building-site.jpg` with the matching
   `assertions-new-20261129-construction.log`.

## Automatic Steam discovery (November 29, 2026)

1. Build/install/update/uninstall now share automatic game discovery on each
   platform. Windows checks HKCU and both HKLM Steam keys, SteamExe, the running
   Steam client and conventional Steam folders. Steam's app-specific uninstall
   InstallLocation supplies a fallback when client discovery is unavailable.
2. Both platforms read current and legacy `libraryfolders.vdf` files from
   `steamapps` or `config`, then use `appmanifest_403190.acf` and its `installdir`.
   This supports other drives and Steam-recorded custom folder names. Valid
   manifest targets take priority over leftover conventional-folder copies.
   Missing libraries/drives are skipped, and a real `Planetbase.exe` is required.
   Multiple valid installations produce a list and require an explicit choice.
3. Linux checks the current user's standard, Debian and Flatpak Steam roots,
   deduplicates symlinked game paths, and searches libraries for Proton 11.0
   and an existing game prefix. Explicit environment/path overrides remain available.
   Updaters pass the chosen location to the freshly pulled installer.
4. Validation: shell syntax checks and all 38 Python integration tests passed,
   including the PowerShell fixture suite's 33 cases. New checks cover
   simulated Windows registry/process routes, other-drive libraries, manifest
   folder names, legacy metadata, stale paths, unplugged Windows drive letters,
   duplicate roots, ambiguity, malformed paths/app IDs, automatic install/remove,
   and both updaters using discovery before a real local Git pull.
   With all path overrides unset, read-only discovery found the local game,
   Steam client, Proton and prefix correctly. `./build.sh` also compiled the
   plugin successfully through the real Proton compiler using discovery;
   Wine emitted its existing FreeType warning.
5. Limits: PowerShell fixtures ran on Linux using PowerShell 7; native Windows
   registry access, Windows PowerShell 5.1 and `.cmd` execution still need
   confirmation on Windows. No gameplay code changed or game session was
   launched for this work; installed files and player saves were not modified.

## Separate experimental VR mod (November 29, 2026)

1. Added `vr/` as a separately compiled BepInEx plugin, DLL, ownership record,
   config and build/install/uninstall commands. It has no dependency on
   Planetbase Tweaks and writes no custom save types or metadata. The original
   gameplay plugin was not modified.
2. Implemented Valve's x86 Unity OpenVR subsystems, a floating capture of the
   original GUI, native window mouse events for laser clicks/dragging,
   controller-ray selection, right-stick flight, height and snap turns,
   recenter and an optional moving comfort aperture. Dependencies are pinned
   by commit and SHA-256 and retain Valve license files.
3. Version 0.1.0 built through the actual Proton compiler. Fifty script tests
   completed successfully, with twelve skips for unavailable PowerShell or
   optional fixture prerequisites. The twelve VR ownership/binding cases
   passed, including copy rollback and preservation of modified files.
4. A separately installed temporary diagnostic passed 26 checks in an actual
   disposable colony: native subsystem discovery, desktop preview GUI capture,
   actual window mouse activation of a captured settings button, camera
   movement/restoration, laser centre/bounds, world ray routing, blocking world
   clicks behind the panel, comfort mask rendering and cleanup. Captured UI
   and desktop views were inspected. The first run found a missing stock
   Unity shader; using the bundled `Sprites/Default` fixed it. Player files
   matched their backups exactly; temporary diagnostic DLL/path were removed.
5. Initial real backend probing without the active headset returned OpenVR
   initialization error 105. The user's subsequent Steam Frame attempt did
   start OpenVR and actions, but both eye textures were rejected continuously
   with `InvalidTexture` (102). The user saw the staging area, a monitor view
   without head rotation, and slow joystick travel. These failures supersede
   any impression that desktop preview checks established playable headset VR.
6. Version 0.1.1 addresses that report: explicitly applies tracked head poses
   to the world/overlay camera transforms and eye views; adds a separate
   `vr/launch.sh` using DXVK through Steam Linux Runtime 3 while preserving the
   ordinary Steam launch options; rejects VR activation in a WineD3D session
   with an explanatory message; raises initial flight speed to 24 and permits
   real-time movement steps up to 250 ms instead of the old 50 ms cap; scales
   and moves the VR settings strip clear of the bottom build menu. Adds
   tracking/input/frame-time logging and a real OpenVR pose fallback.
7. Version 0.1.1 verification: the actual Proton compiler passed without source
   warnings; 51 script tests completed with 12 optional-environment skips.
   The updated disposable-colony diagnostic passed 27 individual checks plus
   its completion marker, including new monitor head-transform and five-FPS
   movement checks. All 24 player files matched their fresh backups and both
   diagnostic files were removed. Evidence: `build/evidence/VR/20261129-011/`.
8. The conventional DXVK launch initially failed before plugin startup:
   the local system had a 64-bit AMD Vulkan driver but no matching i386 driver.
   A separate-session `PROTON_USE_WOW64=1` launch reached the title with both
   playable plugins, started OpenVR, and logged live head position/rotation and
   controller input. No `InvalidTexture` errors appeared, unlike the first
   WineD3D attempt. Initial sampled frame times were 7–11 ms. The launcher now
   defaults its own child to WoW64 and leaves Steam's ordinary options intact.
   This live session is left for the user to assess in the Frame; these logs
   do not independently establish eye alignment or full interface usability.
9. Headset acceptance remains open: visible stereo, head motion,
   eye alignment, readable UI, laser selection/dragging, all native dialogs,
   keyboard focus, comfort during motion and sustained performance. Windows
   execution and coexistence with arbitrary XR mods remain unverified.

## VR wrist HUD and altitude flight (November 29, 2026)

1. After the user confirmed the DXVK/WoW64 headset path worked almost
   perfectly, they requested substantially faster flight, speed increasing
   with altitude, and separate HUD sections docked to the other hand while
   keeping menus/dialogs usable. They also requested an obvious comfort-cone
   toggle.
2. Planetbase VR 0.2.0 replaces the normal colony's full-screen panel with
   cropped native status, resource, toolbar, message, warning and selected-item
   sections above the left controller. Text faces the head; missing tracking
   hides the dock. The capture clears to transparent, removing the former
   gray sheet. Dialog/title UI uses the larger panel automatically; right A
   toggles a full-panel fallback. Laser hits map cropped coordinates back to
   the original controls. A gesture started on UI stays a UI gesture through
   release, protecting world construction when the hand moves.
3. Ground speed is now 60, with `1 + max(0, height) / 30` altitude scaling,
   capped initially at 1,200. These values, the scaling toggle and wrist width
   are independent configuration entries. Height is measured above the
   colony ground plane. The local prototype's 24-unit speed was raised to 60;
   other user data and the original gameplay plugin were preserved.
4. F9 and left trigger both toggle the comfort cone; the hand now has a
   clearly labelled `Cone: ON/OFF` button. The existing adjustable angle and
   transition at rest are preserved.
5. The actual Proton compiler passed. All 51 script tests completed with the
   same 12 optional-environment skips. The disposable-colony diagnostic
   passed 37 checks plus its completion marker, including new altitude
   minimum/cap and quadrupling checks, split UV mapping, controller-following
   pose, tracking-loss hiding, laser hit, native menu opening/closing, head
   camera, world protection and restoration. Rendered captures were inspected:
   separate wrist rows appear beside an unobstructed colony with no gray
   background. Evidence: `build/evidence/VR/20261129-wrist/`.
6. All 24 player files matched the fresh backup after testing; the temporary
   diagnostic DLL/path were removed and 0.2.0 was installed independently.
   The wrist pose in those tests was injected for desktop rendering.
   Live left-controller binding, hand placement/readability, resource-heavy
   colonies, every menu/drag and long-term flight comfort still need user
   headset feedback. Arbitrary mod UI and tooltips have the larger-panel
   fallback.

## VR direction option and compact wrist (November 29, 2026)

1. The user approved the wrist/altitude update and requested controller-directed
   flight as an option, notifications closer to the main controls, and a
   smaller wrist HUD. Version 0.2.1 adds a persistent `ControllerDirection`
   Boolean, selectable in VR settings or with F11. Head direction remains
   the initial choice. Controller mode follows the current right-laser pose,
   including pitch, and pauses right-stick travel if that tracking is lost.
   Head motion still controls viewing independently; altitude scaling and
   vertical flight are preserved.
2. Wrist width now defaults to 0.45 metres, down from 0.65; the installed
   prototype's unchanged 0.65 value was updated to 0.45 for this request.
   A wrist-size slider is available in VR settings. Notifications are centred
   directly beneath the control strip, with a crop sized to current message
   count, and warnings are centred above status instead of far to the left.
3. Real Proton compilation passed. The disposable-colony diagnostic verifies
   controller direction/pitch, head-independence and mode selection, the
   compact wrist width, notification centring, and the existing HUD/camera/
   pointer/cleanup checks. A real notification is supplied in the paused
   fixture, with only that fixture's entry animation advanced for capture.
   Actual hand ergonomics and controller-directed flight feel still need
   headset feedback.
4. The diagnostic passed 41 checks plus its completion marker. Rendered
   capture confirms the smaller dock and visible notification directly below
   its controls. All 24 player files matched backup and the diagnostic
   DLL/path were removed. The user's interruption happened after the pass
   result; no Planetbase process remained when cleanup resumed. The installed
   playable 0.2.1 files match their ownership record. Evidence is retained in
   `build/evidence/VR/20261129-021/`.

## VR tooltips, construction and wrist hiding (November 29, 2026)

1. User report: hover descriptions were clipped at the wrist toolbar's crop;
   right-trigger placement did not work; the native green connection preview
   appeared without its confirmation button; optionally hide a lowered wrist.
   Planetbase VR 0.3.0 addresses these within the separate plugin.
2. Native hover tooltips now render into a separate transparent target. Scoped
   patches measure the actual native tooltip box; a descriptive wrist card
   samples those complete bounds above status. Its ray hits are excluded so it
   cannot steal the underlying button's hover. The larger floating interface
   retains the native tooltip presentation.
3. Game-owned mouse-button call sites now read per-frame controller world
   press/hold/release state. GUI clicks retain native window events, while
   world actions no longer depend on desktop mouse focus or event delivery.
   Tracking/UI ownership loss cancels world releases. Native module and
   component placement rays extend from 150/100 to 20,000 units only in VR;
   collision, terrain and placement validation remain native.
4. The missing world-projected confirmation is replaced in VR with an explicit
   `Connect buildings` control beneath wrist controls. It is shown only for
   native `Selection.isLinkable()` and invokes the normal `onButtonLink`.
   It also appears in the full-panel fallback. Desktop presentation is unchanged.
5. `UI.HideLoweredWrist` defaults to true. Raise the hand near chest height
   and toward the view to show it; lower it or move it behind the viewer to
   hide it. Hysteresis avoids flicker and an active UI gesture holds visibility.
   VR settings provides a toggle, while dialogs/fallback panels remain separate.
6. Actual Proton compilation passed. The protected diagnostic passed 57
   individual checks plus its completion marker. New checks placed a real
   native construction site using controller release through `updateUi` with
   a 250-unit ray, confirmed hold/release timing, selected compatible modules,
   activated the wrist button through window mouse events and verified a
   real cable. Complete native build-tooltip bounds and watch visibility
   checks passed. Rendered captures show the entire Oxygen Generator
   description/costs and the visible connection button beside the green link
   preview. Evidence: `build/evidence/VR/20261129-030/`.
7. All 24 player files matched backup. Diagnostic DLL/path were removed and
   installed 0.3.0 hashes matched its independent ownership record. Physical
   trigger/gesture ergonomics, interior component placement in the headset,
   very long tooltips and every native/modal GUI remain user-feedback limits.
   Tests inject controller states into a desktop preview; they do not establish
   how the new wrist gesture feels in the Frame.

## Windows duplicate Steam paths and VR discovery errors (November 29, 2026)

1. User reported that the Windows updater saw the same Planetbase directory
   twice with different capitalization, while VR install/launch only reported
   `discover.ps1` exit status 1. Both use `Get-GameDirectory`; its
   `Select-Object -Unique` stages compared paths case-sensitively.
2. Added a Windows PowerShell 5.1-compatible path filter using
   `StringComparer.OrdinalIgnoreCase`, normalized full paths, and slash/
   trailing-separator normalization for identity. Steam roots, libraries,
   registered games and fallback games all use it. Genuinely different
   installations still require an explicit choice.
3. VR discovery now emits clean UTF-8 JSON on success and a concise underlying
   PowerShell error on failure. The Python caller preserves that error, using
   stdout or a clear no-output message only when stderr is empty. This exposes
   any additional cause instead of assuming the two previously hidden errors
   must be identical to the updater failure.
4. Reproduced the duplicate-directory failure against the pre-change source
   using disposable case-variant paths, then confirmed the fixed source
   selected one directory. All 54 Python tests passed with no skips, including
   36 PowerShell fixture cases run through a checksum-verified portable
   PowerShell 7.4.6 on Linux. New cases cover case/slash/trailing-separator
   identity, duplicate manifest/fallback paths, VR error propagation and
   successful explicit-path discovery. Existing genuine-ambiguity and updater
   integration cases passed. PowerShell parsing includes the VR discovery
   script. Logs: `build/windows-discovery-fix-tests.log`.
5. Script-only change: no gameplay/plugin rebuild, install, game launch or
   player-data modification was needed. Native Windows PowerShell 5.1 and
   registry/process execution remain Windows confirmation limits. Documented
   a `PLANETBASE_DIR` workaround for older checkouts because the updater runs
   discovery before fetching fixes.

## Windows updater optional compiler argument (November 29, 2026)

1. After Windows VR installation succeeded, the main updater reached its
   installer but failed with `Missing an argument for parameter 'CompilerPath'`.
   It always forwarded the optional compiler switch, even when `CSC_PATH`
   and the explicit compiler argument were unset. Windows PowerShell 5.1's
   native argument handling could drop the empty value and leave a bare switch.
2. The updater now builds an argument array and includes `-CompilerPath` only
   when a value exists. The fresh installer process performs its normal
   .NET Framework compiler discovery otherwise. Custom environment/explicit
   paths, including spaces, remain supported with explicit arguments taking
   precedence. The fresh-process installer/update-retry behavior is preserved.
3. Added a fixture installer that rejects explicitly bound empty compiler
   values. The old updater failed the regression; the fix passes. All 58
   Python integration tests passed with portable PowerShell 7.4.6, including
   unset/blank compiler defaults, custom paths with spaces, explicit override
   precedence and the existing updater failure/retry cases. Log:
   `build/windows-compiler-forwarding-tests.log`.
4. Script-only fix; no game launch, plugin installation or player-data changes.
   Native Windows PowerShell 5.1 still needs confirmation on the user's
   machine. Running `install.cmd` directly provides an immediate workaround,
   since that entry point already lets the installer discover its compiler.

## VR movable menus, wrist default and building sizes (November 30, 2026)

1. User requested movable/closer menus, a 0.35 m wrist default, and a controller
   equivalent to scrolling between native building sizes. Planetbase VR 0.4.0
   adds a `MOVE MENU` handle above floating menus/dialogs. Hold right trigger
   on it and move the controller; left-stick down/up pulls/pushes the held
   panel. Release leaves it in place. The custom pose is shared by floating
   dialogs for that VR session; F10/Recenter restores the normal pose.
   Grabs consume their entire press/release and suppress flight/GUI clicks.
2. Wrist default is 0.35 m. The local saved slider value (about 0.355 m) was
   set to exactly 0.35 for this request; arbitrary saved user settings are
   otherwise preserved by the normal configuration system.
3. During module placement, left-stick up/down selects a larger/smaller size,
   repeating after a short hold. A `− / Size / +` wrist row provides explicit
   buttons too. Input feeds the native Zoom selection so normal patent,
   minimum/maximum and cost rules apply. Left-stick vertical flight is
   reserved for sizing during placement. Right-stick flight remains available.
4. Wrist clicks revealed another native constraint: preview resizing lives
   inside the successful ground-raycast branch. Since UI interaction blocks
   that ray, a scoped update postfix refreshes an already changed preview
   model and costs immediately, then marks it invalid until aimed at valid
   ground again. World input now explicitly rejects UI-owned button releases
   in `GameStateGame.updateUi`, preventing size-button clicks from placing a
   site underneath the UI.
5. Real Proton compilation passed and the disposable-colony diagnostic passed
   71 individual checks plus its completion marker. New assertions cover menu
   handle acquisition, movement, depth adjustment, release consumption,
   retained pose and recenter; native preview grow/shrink, minimum/maximum
   sizes, left-stick resize, and real window activation of wrist plus without
   placement. Existing site placement, cable construction, tooltip and
   lifecycle checks passed. Moved-menu and building-size captures were
   inspected; evidence is in `build/evidence/VR/20261130-040/`.
6. All 25 player files matched the fresh backup. Temporary diagnostic DLL/path
   were removed and installed playable VR hashes matched their ownership
   record. The main-mod updater changes already present in the workspace
   were preserved. Native Windows gameplay, physical grab feel, extra-size
   patent acquisition and every possible menu layout remain verification
   limits; runtime input tests use controlled controller poses/edges.

## Multi-Dome fitness and colony games (December 12, 2026)

1. Built and installed Planetbase Tweaks 1.8.0 on Linux with Proton. The
   Multi-Dome gains nine components including a Sports Terminal and three
   Advanced Sports Science unlocks. Existing exercise equipment also trains
   colonists. Optional fitness, workout time and competition metadata retain
   progress. New equipment type IDs and the acquired patent require the mod.
2. The disposable diagnostic exercised native menu callbacks, patent locks and
   delivery, placement in large domes, existing and new workouts, full-morale
   idle targeting and arrival, simulation gains, walking, work, sleep, decay,
   disabled terminal pause, a bar screen broadcast and spectator recovery.
   Three entrants qualified in a controlled Olympics. Restarting with the meet
   halfway through restored the patent, workout and timer. A second restart
   retained the single winner, cooldown and podium. A copy of an earlier
   colony loaded without fitness or an active meet.
3. Inspected the native Multi-Dome material, exercise anchors and character
   rig. New meshes use the existing painted rails, pads and metal atlas.
   Checked 64px and 32px icons, disabled and enabled menus, individual
   machines, an occupied dome, live presses and the bar display. Fixed a
   terminal layout overlap using native clickable labels and accounted for
   both halves of the video shader's texture. See `build/evidence/Sports/20261212/`
   for local captures and [the diagnostic](../tests/Sports/README.md).
4. Removed the test DLL and marker. All 26 player files matched their backup.
   A regular Steam launch loaded 1.8.0 with the existing VR plugin and reached
   `GameStateTitle`. Some automated exits, including the reload and old-save
   checks, logged native crashes after `Application quitting`. Cause unknown.
5. Balance is provisional. The harness controlled time, placement and some
   interactions. Long-term attendance, crowded paths, all competition formats,
   every pose and body combination, smaller dome layouts, physical mouse input,
   VR interaction and native Windows gameplay remain unverified.

## Large-colony rendering (December 12, 2026)

1. Reproduced the slowdown on Planetbase 1.4.2 under Proton using a scratch
   copy with 187 colonists, 106 bots, 146 modules and 172 connections.
   Version 1.8.0 averaged 28.85 FPS paused and 28.52 FPS running at night in
   the saved wide view. The fixed simulation update took about 0.85 ms per
   tick. A separate paused test found 47 shadow-casting dome lights. Removing
   only their shadows raised the frame rate from roughly 29 to 47 FPS.
2. Installed 1.8.1 through `./install.sh`. Dome shadows retain native strength
   through 65 units, fade smoothly to 90 and turn off beyond that distance.
   The main directional light limits shadows from resources, props, indoor
   characters and components to 90 units. The camera keeps its normal draw
   distances, and the simulation, saves and global graphics settings are
   unchanged. `Performance.OptimizeDistantShadows` defaults to true.
3. The [repeatable benchmark](../tests/Performance/README.md) ran in separate
   Steam processes with the 1.8.1 option off and on. The same saved camera,
   3840×2160 resolution and quality index 3 were used, with VSync temporarily
   disabled to measure throughput. Each running sample covers 240 frames.
   The paused pan covers 180 frames.

   | Scene | Off, FPS | On, FPS | Off → on, 95th-percentile frame time |
   | --- | ---: | ---: | ---: |
   | Night, 1× | 28.15 | 61.20 | 43.19 → 18.09 ms |
   | Day, 1× | 48.13 | 58.01 | 23.02 → 19.23 ms |
   | Night, paused pan | 27.20 | 43.57 | 43.74 → 25.72 ms |
   | Night, cutaway at 4× | 29.00 | 43.99 | 41.20 → 25.70 ms |

4. The saved view kept all 47 powered lights lit, with 8 full, 6 fading
   and 33 distant shadows omitted. Checks passed for paused close-up and
   return, light recreation after power loss, the point-shadow quality flag,
   daylight cleanup, a second night, unchanged camera distances and restoring
   the shared main light at the title. Inspected daytime and nighttime
   captures. Distant interiors can look slightly brighter. Local evidence
   including a comparison slider is in `build/evidence/Performance/20261212/`.
5. Removed the temporary diagnostic and marker. All 27 player files matched
   the backup and the installed DLL matched its ownership hash. A regular
   Steam launch reached `GameStateTitle` with 1.8.1 enabled and the existing
   VR plugin. Some automated exits on both plugin versions logged a native
   crash after `Application quitting`. The cause remains unknown.
6. These short desktop measurements use controlled times of day and a single
   colony. They do not predict FPS with VSync active or establish performance
   in other colonies, on native Windows, in a headset or during extended play.

## Oxygen generator upgrades (December 12, 2026)

1. Installed Planetbase Tweaks 1.9.0 on Linux/Proton. The native O₂ action
   on a finished generator opens a four-level upgrade window. Century or
   its 100-colonist population check unlocks purchases. Small capacity goes
   from 20 to 30, 40, 50 and 60. Large capacity goes from 30 to 45, 60, 80
   and 100. Rated power and water scale at one unit of each per 20 people.
   Existing size, connections and native oxygen circulation stay intact.
2. Each step doubles the previous material cost. The first costs 3 metal,
   2 bioplastic and 1 semiconductor for small or 5, 3 and 2 for large.
   Installation immediately consumes free physical crates with no coin
   charge, downtime or delivery job. Only upgraded modules write the optional
   `tweaks-oxygen-level` child. Keep the mod for the added capacity.
3. All five [diagnostic phases](../tests/OxygenUpgrades/README.md) passed
   on copies of 21- and 213-colonist colonies. Checked the early lock, all
   eight upgrades, missing materials, cancellation, reservations made after
   preview, double clicks, maximum levels, protected supplies, utility draw,
   outages and recovery. The large colony had no free chips, so the diagnostic
   supplied test chips. A fresh process restored both levels, an unchanged
   third generator, all three material totals and the coin balance. Missing,
   malformed and out-of-range levels defaulted to zero.
4. Compared the same low-oxygen rooms after 60 simulated seconds. The single
   upgrade was on the lowest-oxygen large generator. The maximum test also
   upgraded a small generator elsewhere. These were short separate runs and
   colonist movements can vary.

   | Room | Initial | Unchanged | Large level 1 | Both at level 4 |
   | --- | ---: | ---: | ---: | ---: |
   | Generator | 73.9% | 75.9% | 79.2% | 92.0% |
   | Multi-Dome | 69.6% | 71.7% | 74.7% | 85.6% |
   | Bar | 67.3% | 68.9% | 72.8% | 83.2% |
   | Cabin 20383 | 67.7% | 71.8% | 73.8% | 82.1% |

5. Inspected the generator action and locked, short, ready, intermediate
   and maximum windows. Local captures and logs are in
   `build/evidence/OxygenUpgrades/20261212/`. Removed the diagnostic and
   marker. All 28 player files matched the backup. The installed DLL matched
   its ownership hash and a regular Steam launch reached `GameStateTitle`
   with Tweaks 1.9.0 and the existing VR plugin.
6. Four of the five automated exits logged a native crash after
   `Application quitting`, also observed on earlier versions. The cause
   remains unknown. Physical mouse input, native Windows, VR, challenge
   play, long-term balance and unrelated gameplay suites remain unverified.

## Oxygen upgrade deliveries (December 12, 2026)

1. Built and installed 1.9.1 on Linux/Proton. The window previews only the
   next level and accepts one order per generator even with no supplies.
   This replaces 1.9.0's instant payment. Colonists and carrier bots deliver
   materials using construction jobs. A built generator keeps its existing
   output until the last crate arrives. Completion installs the level and
   posts a notification. Costs, Century unlock and capacities are unchanged.
2. In a disposable 213-colonist colony with no free semiconductors, colonists
   began hauling to the large generator. Saved after one metal arrived with
   another crate still being carried. A fresh process restored both crate
   identities and nine remaining deliveries. After supplying test chips,
   colonists and bots finished the job autonomously. Capacity rose from
   30 to 45, with 2.25 kW and 2.25 water demand.
3. The [five runtime phases](../tests/OxygenUpgrades/README.md) passed.
   Controlled arrivals verified all eight costs, no coin charge, duplicate
   order and surplus protection, trade reservations, cancellation with a
   crate in transit, removal with partial deliveries, both maximum levels,
   utility outages and a completed-save restart. The early lock held with
   ample supplies. Inspected next-level, delivery, locked and maximum
   windows. Local evidence is in `build/evidence/OxygenUpgrades/20261212/`.
4. Removed the diagnostic and marker. All 29 player files matched their
   backup and the installed DLL matched the ownership record. A normal
   Steam launch reached `GameStateTitle` with Tweaks 1.9.1 and VR 0.4.0.
   Two diagnostic exits logged the previously seen native crash after
   `Application quitting`. The resume process stalled after input shutdown
   and was terminated after passing its checks. Cause unknown. Physical
   mouse clicks, native Windows, headset controls, multiple simultaneous
   orders and extended hauling at higher levels remain unverified.

## Oxygen upgrade construction (December 12, 2026)

1. Added installation work after delivery, initially in 1.9.2 and included
   in the combined 1.10.0 build installed on Linux/Proton. One Engineer or
   Constructor bot works inside the generator using the native construction
   interaction. Levels 1–4 take 15, 20, 25 and 30 work seconds at normal
   speed. Existing capacity and utility demand remain until completion.
   The O₂ window shows the wait, assigned builder and percentage. Cancelling
   releases the delivered crates and clears the work.
2. All six [diagnostic phases](../tests/OxygenUpgrades/README.md) passed
   across the test runs. The controlled checks exercised both builder types,
   rejection of a Carrier, no unattended progress, all levels on both sizes,
   worker replacement, cancellation during work and final inventory totals.
   A 1.9.1 partial delivery save also continued in 1.9.2.
3. A fresh 1.10.0 order in a disposable colony progressed from a shortage
   through normal deliveries and builder dispatch. Saved with a Constructor
   at 27% and all ten crates stored. The first reload restored the builder
   and progress but simulation halted in `UraniumMining.Update` because an
   unstaffed mine had no interaction list. Added an empty-worker guard,
   rebuilt and reinstalled. The same save then restored the worker and
   exact progress and completed one level, releasing the builder. Output
   rose from 30 to 45 and both utility demands rose from 1.5 to 2.25.
   Only the affected finish phase was repeated after the guard.
4. Inspected the running Constructor's tool effects, progress display and
   Engineer assignment. Local captures and logs are in
   `build/evidence/OxygenUpgrades/20261212/`. Removed the diagnostic and
   marker. All 29 player files matched their backups and the installed DLL
   matched its ownership hash. A regular Steam launch reached `GameStateTitle`
   with Tweaks 1.10.0 and the existing VR plugin.
5. Some automated exits again logged a native crash after `Application
   quitting`. The cause remains unresolved. Native Windows, headset input,
   long-term balance and the full nuclear regression suite were not tested.

## In-game help and UI polish (December 12, 2026)

1. Added **Help → Planetbase Tweaks** in 1.10.1. The twelve topics use
   the native help window, icons, related-topic emphasis and navigation.
   Selected custom buildings, equipment, resources, robots and ships link
   to their topic. Oxygen, sports and fleet windows have native help buttons.
2. Shortened build and patent tooltips and moved operating instructions to
   Help. The reactor selection panel keeps native power and cooling values,
   adds a fuel indicator with the reserve count on hover, and shows a short
   fault when needed. The locked build choice names Nuclear Fission once
   the building prerequisite is met.
3. Used native icons and aligned values for oxygen and fitness, shortened
   fleet and sports instructions, and styled telescope countdowns with the
   game's panel, warning icons and urgent color. The presentation work leaves
   simulation rules and save data unchanged.
4. Proton compilation and 58 script tests passed. The
   [UI diagnostic](../tests/Help/README.md) passed on a disposable copy of a
   colony. It checked all topic links, native navigation, the reactor's
   selection and patent states, and contextual help on feature windows.
   Inspected 3840×2160 captures of help, both reactor states, vanilla and
   reactor build tooltips, oxygen, fitness, sports, fleet and paused warnings.
   Captures and logs are in `build/evidence/Help/20261212/`.
5. Removed the diagnostic. All 29 player files matched their backups, the
   installed DLL matched the ownership record, and regular Steam startup
   reached `GameStateTitle` with Tweaks 1.10.1 and the existing VR plugin.
   The first automated exit logged the previously observed native crash
   after quitting. Later UI runs exited without it. Physical pointer input,
   other resolutions, native Windows and headset presentation were not
   checked. The new help articles are in English.

## Help icon refinements (December 12, 2026)

1. Version 1.10.2 uses the Reinforced Robotics patent symbol in the native
   green for Reinforced Bots. Trading Fleet and Trade Voyages both use the
   base game's Trade help icon.
2. The Proton build and help diagnostic passed. The rendered Help index
   showed both icons. Evidence is in `build/evidence/Help/20261212-icons/`.
   The diagnostic exited with the previously observed native crash after
   quitting. Removed the diagnostic and verified the player files and
   installed plugin hash.

## Exercise Bike icon (December 12, 2026)

Replaced the single-wheel outline with two matching tires and a simpler
frame. Built and installed with Proton. Checked an offline 64px/32px
comparison against the previous icon and native treadmill in
`build/evidence/Sports/20261212/bike-comparison.png`. The live menu was
not rechecked.

## Pause menu settings (December 12, 2026)

1. Version 1.11.0 adds Settings below Save Game. The native Settings and
   Controls screens run inside a paused window without replacing the colony.
   Quality changes use the gameplay camera setup. Back and Esc return one
   level, except for native binding and reset dialogs.
2. Built and installed with Proton. A diagnostic on a disposable colony
   verified Settings → Controls → Settings → Game Menu, pause throughout,
   music volume change and restoration, Save Game still enabled and resume.
   Reapplied the current quality level. The first screenshots caught a
   clipped slide-in; after removing the offset, both panels fit at 3840x2160.
   See `build/evidence/PauseSettings/20261212/`.
3. All 32 player files matched backups. Both automated exits logged the
   previously observed native crash after application shutdown began.
   Removed the diagnostic, verified the installation hash and confirmed
   normal Steam startup to title with Tweaks and the existing VR plugin.
   Physical clicks, Escape, rebinding, switching languages, resolutions
   and quality levels, headset display and native Windows remain unchecked.

## Live SFX volume (December 12, 2026)

1. Version 1.11.1 updates playing effects when SFX Volume changes, including
   ship and weather sources outside the normal sound pool. Preserve per-clip
   random volume through mute, leave music alone and refresh rain attenuation.
   Both builds now reference Unity's AudioModule.
2. Built and installed with Proton. In a paused disposable colony, changing
   the native setting from 8 to 4 halved active construction and ship engine
   source volumes without resetting the construction loop. Mute, unmute,
   a repair loop started muted, per-sound attenuation and unchanged music
   passed. Measured source values, not speaker output. Actual weather events
   and native Windows gameplay were not tested. Results are in
   `build/evidence/PauseSettings/20261212/sfx-results.txt`.
3. All 58 script tests passed including PowerShell fixtures. Removed the
   diagnostic, verified all 33 player files and the installed plugin hash,
   and checked regular Steam startup with Tweaks and the existing VR plugin.

## Resume after graphics quality changes (December 12, 2026)

1. The player log located the exception at `updateDayNightCycle` IL offset
   `0x82`: the environment still referenced the previous camera's scattering
   material. Version 1.11.2 rebinds the replacement camera's material and
   refreshes lighting at the unchanged colony time. Both builds reference
   `Assembly-CSharp-firstpass.dll` for the image effect's base class.
2. Tested on a disposable copy of `save28.sav` using native settings and
   menu callbacks. Ten camera replacements across all four quality levels
   retained the correct live material and frozen clock. Five resumes
   advanced time through 239 day/night updates without the exception.
   Results: `build/evidence/PauseSettings/20261212/quality-results.txt`.
3. All 58 script checks passed. Removed the diagnostic, verified the
   installation hash and all 34 player files, and confirmed normal Steam
   startup with Tweaks and VR. Physical input, unrelated combinations of
   settings and native Windows gameplay were not tested.

## December 12, 2026 - Automatic Colony Games

Installed 1.12.0. At the first night-to-day transition after cooldown,
colonists rotate through eligible events across operational terminals.
The colony-wide terminal switch defaults on. Manual starts remain available.

The [Sports diagnostic](../tests/Sports/README.md) passed on a disposable
completed-meet save. Controlled clock transitions checked cooldown, daytime
expiry, disabled hosts, the manual switch and rotation between Running and
Olympics. Mode and rotation passed XML round trips, not full restarts.
Natural multi-day timing, multiple hosts and visual layout remain unchecked.
The automated exit crashed after input shutdown. Removed the diagnostic,
verified all 34 player files unchanged and reached title normally with
Tweaks and VR.

## Twin Airlock outbound door (December 14, 2026)

The module now finishes each exterior close clip after the exiting colonist
releases the lane. The Proton `new` diagnostic passed, including open,
intermediate and closed rotations measured through native module updates.
This was a pose check, not a visual review. All 44 player files matched
the backup. Removed diagnostics and verified the install hash and normal
Steam startup.

## References

- BepInEx 5 release: https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6
- BepInEx installation guide: https://docs.bepinex.dev/articles/user_guide/installation/index.html
