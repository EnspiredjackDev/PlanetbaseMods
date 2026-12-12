# Planetbase Tweaks: guide for future agents

This is a working mod for the user's local Windows copy of Planetbase, running
on Linux through Steam Proton. Extend the existing working setup. The user
wants more endgame content, small playable additions, simple install/uninstall
commands, and a Markdown plan that stays current.

Last reviewed: November 22, 2026. This guide describes the code and local setup
at that point; inspect current files and logs before assuming the environment
or installed plugin still matches.

## Start here

1. Read `README.md`, `docs/PLAN.md`, `docs/STRUCTURE.md`, and the source for the
   feature being changed. For visual additions, also follow **Art direction**
   below. Before runtime tests, read
   [the testing runbook](docs/TESTING.md) for harness recipes and known traps.
2. Check for existing user edits with `git status`. This workspace is now a
   Git checkout; preserve unrelated staged, unstaged, and untracked work.
3. Check whether Planetbase is running before installing, removing plugins,
   or starting an automated game session. Preserve the user's active session.
4. Make a focused change, build it, and test the actual behavior in a disposable
   colony when gameplay changes. Update `docs/PLAN.md` with the outcome and limits.
5. Leave a normal playable installation: remove temporary test plugins and
   test-only changes, then check a regular Steam launch when runtime testing
   was needed.

Routine work within the user's request can proceed without repeated
confirmation. Protect existing saves, unrelated mods, and the working Steam
configuration. Do not expand a small feature request into a loader migration,
large refactor, or endgame redesign without a reason.

## Environment and useful paths

| Item | Local path or value |
| --- | --- |
| Workspace | `/home/jack/Documents/planetbaseMods` |
| Steam | `/home/jack/.steam/debian-installation` |
| Game | `/home/jack/.steam/debian-installation/steamapps/common/Planetbase` |
| Steam app ID | `403190` |
| Proton | `/home/jack/.steam/debian-installation/steamapps/common/Proton 11.0` |
| Compatibility data | `/home/jack/.steam/debian-installation/steamapps/compatdata/403190` |
| Windows prefix | Compatibility data directory + `/pfx` |
| Game assemblies | Game directory + `/Planetbase_Data/Managed` |
| Installed mod | Game directory + `/BepInEx/plugins/PlanetbaseTweaks.dll` |
| Loader log | Game directory + `/BepInEx/LogOutput.log` |
| Game log | Prefix + `/drive_c/users/steamuser/AppData/LocalLow/Madruga Works/Planetbase/Player.log` |
| Saves | Prefix + `/drive_c/users/steamuser/Documents/Planetbase/Saves` |
| Settings and profile | Sibling `Settings` and `Profile` directories beside `Saves` |

Verified baseline: Planetbase **1.4.2**, a **32-bit Windows Unity Mono** game,
Unity **2022.3.62f2**, BepInEx **5.4.23.6 Windows x86**, Proton **11.0**, and
Planetbase Tweaks **1.7.0**. The loader's log may describe the OS as Bits64;
`file Planetbase.exe` identifies the game executable as PE32/i386. Choose the
loader architecture for the game executable.

The user's working Steam launch options are:

```text
WINEDLLOVERRIDES="mscoree,mshtml=" PROTON_USE_WINED3D=1 %command%
```

Preserve these. The loader additionally needs a per-game Wine registry override:
`HKCU\Software\Wine\DllOverrides`, value `winhttp`, data `native,builtin`.
`install.sh` manages this in the Planetbase prefix. Do not substitute a global
Wine override or overwrite the launch options to enable the loader.

## File map and commands

| File | Purpose |
| --- | --- |
| `src/PlanetbaseTweaks/Plugin.cs` | BepInEx entry point and Harmony initialization |
| `src/PlanetbaseTweaks/Features/IntroSkip/` | Esc landing skip state and patches |
| `src/PlanetbaseTweaks/Features/Datacenter/` | Building types, patches, mining, and generated art |
| `src/PlanetbaseTweaks/Features/HazardCountdown/` | Telescope warning capture, countdown HUD, and detection persistence |
| `src/PlanetbaseTweaks/Features/ReinforcedRobots/` | Trading patent, reinforced chip production, robot identity/wear, and armour |
| `src/PlanetbaseTweaks/Features/TradingFleet/` | Owned ships, trade ports, cargo logistics, market, production, UI, and persistence |
| `src/PlanetbaseTweaks/Features/NuclearPower/` | Bot-only uranium mining, fuel rods, cooled/spare-maintained reactors, art and saves |
| `build.sh`, `install.sh`, `uninstall.sh` | Convenient root entry points; delegate to `scripts/` |
| `scripts/build.sh` | Recursively compiles runtime C# sources into `build/PlanetbaseTweaks.dll` |
| `scripts/install.sh` | Builds and installs, verifies loader hashes, records ownership and plugin hash |
| `scripts/uninstall.sh` | Removes recorded, unmodified files while preserving unrelated mods |
| `update.sh`, `update.cmd`, `scripts/update.sh`, `scripts/update.ps1` | Fast-forward pull and install; skip matching successfully installed revisions |
| `build.cmd`, `install.cmd`, `uninstall.cmd` | Windows entry points, delegating to PowerShell scripts |
| `scripts/windows-common.ps1` | Windows PowerShell 5.1 build, Steam library discovery, loader ownership |
| `scripts/steam-common.sh` | Shared Linux Steam library, game-manifest and Proton/prefix discovery |
| `README.md`, `vr/README.md` | Player introductions and quick installation steps |
| `docs/GUIDE.md` | Tweaks costs, controls, save compatibility and advanced installation |
| `docs/PLAN.md` | Feature plan and dated verification history |
| `docs/STRUCTURE.md` | Folder tree, responsibilities, and conventions for adding features |
| `docs/TESTING.md` | Runtime testing procedure, harness compilation, pitfalls, and regression cases |
| `reference/il/Assembly-CSharp.il` | Large local IL disassembly useful for researching game methods |
| `tests/` | Test instructions and future harness source; excluded from the runtime build |
| `tests/test_scripts.py` | Isolated script integration checks using temporary fixtures and fake Proton |

Keep new features under `src/PlanetbaseTweaks/Features/<FeatureName>/`.
Follow `docs/STRUCTURE.md` for assets, shared code, research, and test placement.
Preserve existing class names and namespaces during file moves, especially
the save IDs. Avoid rebuilding a flat collection of files at the project root.

From the workspace:

```bash
for script in build.sh install.sh uninstall.sh update.sh scripts/*.sh; do bash -n "$script"; done
./build.sh
./install.sh
./uninstall.sh
```

These are separate operations, not a sequence to run automatically.
`build.sh` compiles only; `install.sh` also builds. Close the game before
installation or uninstallation; both scripts enforce this. A documentation
change does not need a rebuild or game launch.

Run `python3 -m unittest discover -s tests -v` after changing build/install
scripts or their entry points. These checks use temporary directories and fake
Proton; they do not touch the installed game, real prefix, or network. The real
Proton compiler still needs to validate C# changes.

The scripts accept `STEAM_DIR`, `PLANETBASE_DIR`, `PROTON_DIR`, and `COMPAT_DIR`.
Without overrides, Linux scripts discover Steam under the current user's home,
including Debian and Flatpak roots. Both platforms read current/legacy
`libraryfolders.vdf` records and app manifest `403190` for the install folder.
Linux searches discovered libraries for Proton 11.0 and the existing game prefix.
`STEAM_DIR` limits discovery to that client and its libraries; `PLANETBASE_DIR`
selects an exact installation. Multiple valid installations require an explicit
choice. Keep discovery shared across build/install/update/uninstall.
Root entry points resolve
paths relative to their own location and work from other current directories.

The build uses Proton's bundled Wine Mono `lib/mono/4.5/mcs.exe` through
`proton runinprefix`, with `STEAM_COMPAT_CLIENT_INSTALL_PATH` and
`STEAM_COMPAT_DATA_PATH`. Paths to assemblies are converted to Windows `Z:`
paths. It references the installed BepInEx/Harmony libraries and the game's
own managed assemblies. No system Mono, .NET SDK, Unity editor, or Windows
development machine is required by this workflow. Use syntax supported by
this compiler. All `.cs` files under `src/PlanetbaseTweaks/` are included
automatically in sorted order. Keep test sources outside that tree; add any
required Unity module references explicitly to `scripts/build.sh`.

### Native Windows scripts

`build.cmd`, `install.cmd`, and `uninstall.cmd` invoke the matching scripts
under `scripts/` with Windows PowerShell 5.1. They accept a game-folder argument
or `PLANETBASE_DIR`; otherwise Steam registry/library-file discovery is used,
including both HKLM Steam keys, HKCU, SteamExe, the running client, and Steam's
app-specific uninstall InstallLocation as a fallback. Manifest targets take
priority over unregistered conventional-folder copies. Skip missing drives.
`STEAM_DIR` overrides the Steam root and `CSC_PATH` overrides the .NET Framework
4 `csc.exe` path. Keep the assembly reference list in `Invoke-TweaksBuild`
(`scripts/windows-common.ps1`) synchronized with `scripts/build.sh`.
`PLANETBASE_NO_PAUSE=1` suppresses the `.cmd` wrappers' closing pause.

Windows installation uses the same pinned x86 loader and hashes, validates
the game's PE architecture, builds against a staged loader before changing
the game, and rolls back deployment copy failures. It never edits Wine
registry overrides or Steam launch options. Windows records use the existing
marker/manifest filenames with `platform=windows`; the PowerShell commands
refuse another platform's record. Do not point the Linux scripts at a native
Windows installation or copy ownership records between platforms.

The Windows uninstaller retains records when other mods or modified loader
files remain, allowing cleanup to be retried. The PowerShell fixture suite
(`tests/windows_scripts.Tests.ps1`) runs without Pester; the Python test runner
includes it when PowerShell is available. Fixtures passed under PowerShell
on Linux on November 21, 2026. Native Windows compilation, registry discovery,
`.cmd` execution, and game startup remain unverified; no gameplay code changed.

## Current behavior to preserve

### Oxygen generator upgrades

`Features/OxygenUpgrades/` leaves `ModuleTypeOxygenGenerator` unchanged.
Level belongs to the individual module, saved in `tweaks-oxygen-level` only
for levels 1–4. Apply the output bonus through `Module.getOxygenGeneration`
and utility costs through `getMaxPowerGeneration` and `getMaxWaterGeneration`.
These feed cached grid values, so refresh both after spending materials.
Keep native oxygen propagation and the power, water and operational checks.

The upgrade button queues the next level regardless of available stock.
Keep the module built. Native construction AI uses `mPendingConstructionCosts`
and subtracts inbound targeters when predicting demand. Only pending upgrades
take interior deliveries. On arrival, unload before stowing the actual busy
crate in a saved `ResourceContainer` under `tweaks-oxygen-deliveries`. An
empty demand list lets native construction AI find the upgrade. Keep
`InteractionBuild` for worker movement, effects, speed and persistence,
but skip `Construction.startBuilding` for finished generators, including
on reload. Save the accumulated `work` on the order. Only completed
installation consumes the contents. Cancellation releases those same
crates and leaves carried supplies alone. Restore demand after
`Module.create(XmlNode)` calls `onBuilt`, which clears pending costs on load.
`GameGui` refreshes its window once per 64 fixed updates.
See `tests/OxygenUpgrades/README.md`.

### Twin Airlock

`Features/TwinAirlock/` registers the persistent `ModuleTypeTwinAirlock` ID
in Build Interior. It costs a fresh copy of the vanilla Airlock cost plus
2 metal and 2 bioplastic (3/3 total), with native size-0 flags and power.
Existing Airlocks are unchanged; this is a separate build choice.

Keep the native `InteractionAirlockEnter/Exit` types, stages, suit changes,
oxygen use, carrier attachments and saved progress. A scoped transpiler
changes only the single-user admission check for twins. Weak-table bookings
hold one occupant per chamber; `tweaks-airlock-lane` persists the booking on
each native interaction. A departing/cancelled occupant releases only its
own lane. Restore queued `-1` bookings without claiming a chamber while
other interactions are still loading.

The model is **one** native airlock shell, not two joined shells: half-width
door pairs sit in the native openings and each lane gets a half-width clone of
the native `inner_door_frame`. Keep the native door nodes as animation samples,
but clear their `MeshFilter.sharedMesh` rather than only disabling renderers:
`Construction.onBuilt` reveals the finished building with
`setVisibleRecursive(mModel, true)`, which re-enables every renderer it finds.
The native exterior door also carries the dome's `DomeStaticTranslucent` tag,
so clear its tag to keep it out of tag lookups. Native door clips also reset
the other door's pose: sample each, retain its relevant transforms, stop
animation, then apply both poses. This respects simulation time and restores
door poses from saved stages.

**Never wrap the model in an extra GameObject.** `Construction.onPlaced` calls
`hideAllButFloors`, which walks only the model's direct children and hides
every one that is not tagged `DomeFloor`; `initBuildtasks`/`addBuildTask` also
reject any tagged object whose parent is not `mModel`. A wrapper therefore
leaves a placed-but-unbuilt building completely invisible and gives it no
staged build animation. The returned native shell must stay the model root so
`airlock_floor` (`DomeFloor`), `airlock_base` (`DomeBase`), `airlock_opaque`
(`DomeStatic`) and `airlock_translucent` (`DomeStaticTranslucent`) are direct
children. Keep both shell tags intact so Show Tops leaves the roof visible
like the vanilla Airlock. The shell itself provides native repair and grid bounds.

Custom renderers must use layer 11: the colony colour is a
`MaterialPropertyBlock` colour that `GameObjectExtensions.setColorPropertyRecursive`
applies only to the layer mask used by built constructions (layers 11, 12, 13
and 22). Anywhere else, added meshes keep the untinted atlas and render dark.
Custom bulkhead pieces stay untagged.

Lane walking points must stay inside a corridor's width and converge at the
corridor mouth (entry x ±0.45, chamber x ±0.66, exterior x ±0.53); points near
the old two-shell centres put people into the connection wall. Give custom
meshes explicit outward normals — winding alone is easy to invert and leaves
faces lit from inside. See `tests/TwinAirlock/README.md` for protected runtime
checks.

### Esc landing skip

The actual game type is spelled **`IntroCinemetic`**. Do not "correct" it.
`GameStateGame.update` detects Escape during that cinematic and captures its
private `mColonyShip` through Harmony's `AccessTools`.

The `ColonyShip.update` postfix advances the normal ship update up to 80 extra
times per call, with a recursion guard. Once the ship is done,
`IntroCinemetic.update` restores the camera and ends the cinematic.
Escape's key release is consumed to avoid immediately opening another menu.
State resets in `GameStateGame.destroy`.

Keep the normal landing, crew spawning, and cleanup stages. Simply removing
the camera cinematic before the ship finishes is not a replacement for this
sequence.

### Datacenter and Server Racks

Build a **Factory**, then **Build Interior → Datacenter**, then use the
Datacenter's **Edit** menu to place **Server Racks**.

| Item | Metal | Bioplastic | Semiconductors | Operational power draw |
| --- | ---: | ---: | ---: | ---: |
| Datacenter | 12 | 10 | 4 | 3 kW |
| Server Rack | 4 | 2 | 5 | 2 kW |

The Datacenter is a separate `ModuleTypeDatacenter`, using the medium Control
Center shell, restricted to size index 1. The rack is a separate `ServerRack`
component with generated geometry. The module's raw `mPowerGeneration` is
`-2000`; the game's size factor makes its actual draw 3 kW. Do not change
that field to `-3000` merely to match the player-facing number.

`ModuleTypeDatacenter` uses the Factory's vanilla `LayoutType.Cross` and
`FlagSnapComponents`: four rack bays, one per quadrant, around a + shaped
central aisle. Vanilla's cross layout supplies snapping, wall limits, aisle
clearance, and navigation. At the current rack radius and module size, bay
centres are approximately ±1.70125 on both module-local axes. The Control
Center shell has no fixed `AnchorPoint` slots overriding this layout.
There is no custom placement patch. The earlier `DatacenterPlacement`
wall/entrance filter was removed at the user's request: it left an irregular
three-rack arrangement in a connected building. Preserve the simple Factory
layout and keep all four bays usable. Existing saved racks retain their
positions; do not reposition components in load/update hooks.

Each operational rack earns **18–22 ordinary trade coins per full running
colony day**. Completed cycles from every Datacenter accumulate in one
colony-wide balance, paid with one notification at the next colony day boundary.
Days with no completed cycles produce no message. Progress uses simulation time divided by
`EnvironmentManager.getInstance().getTime1Day()`, not wall-clock seconds.
Disabling the rack or its building, or losing power, pauses mining.

`Mining.RateForDay` deterministically hashes the colony day. All racks share
the rate for the day on which their production cycle finishes. Reloading
does not reroll the daily rate. This is an in-game economy mechanic; it has
no network connection or real cryptocurrency mining.

### Telescope hazard countdowns

`Sandstorm`, `Blizzard`, and `SolarFlare` each have a private
`mTimeToNext<Type>` simulation timer and `updateDetection(timeLeft, timeStep)`.
Vanilla rolls telescope interception when crossing 300 and 120 seconds.
The scoped transpiler replaces only the two successful `MessageLog.addMessage`
calls in each detection method with a wrapper that records the hazard after
adding the original message. Do not infer detection from timer proximity or
roll the interception chance again: either would reveal missed warnings.

`HazardCountdown` reads the original timer and divides by
`TimeManager.getTimeScale()` for the displayed time at current speed.
While paused it displays the frozen time at 1x. The `GameStateGame.onGui`
postfix draws below the top-left colony panel, hides during cinematics,
windows and Space's hidden UI, and restores GUI color after drawing.
These sources need the game's IMGUI and text rendering module references.

Solar flares can only trigger when `getTimeOfDay() < 0.25f` and no other
disaster is in progress, even after their timer becomes negative. Show an
earliest countdown followed by the appropriate waiting status; do not
promise a precise flare arrival or force a trigger.

Only detection knowledge is added to saves, using an optional
`tweaks-telescope-detected` Boolean child in each vanilla hazard node.
Original timers stay in vanilla persistence. Missing flags mean unknown;
loading must not replay warning messages. Trigger patches forget a warning
and `DisasterManager.destroy` clears the colony's transient warning set.

### Reinforced robots

The 800-coin base-value **Reinforced Robotics** patent uses the vanilla
semiconductor/bot merchant category and vanilla random patent offers.
It unlocks a **Reinforcement Foundry** in the Factory and a **Reinforced Bot
Workshop** in the Robotics Facility. Both machines use engineers and normal
production; Constructor and Driller selection still needs the original patents.

- Foundry: 2 metal, 1 bioplastic, 1 semiconductor to build; 1 kW.
  Consumes one semiconductor and one metal per reinforced semiconductor,
  with a 180-simulation-second work period before engineer speed modifiers.
- Workshop: 4 metal, 2 bioplastic, 2 semiconductors to build; 4 kW.
  Consumes one each of metal, bioplastic, semiconductor, and reinforced
  semiconductor per bot, with a 630-second period (vanilla is 420).
- Reinforced bots retain vanilla `Carrier`, `Constructor`, and `Driller`
  specializations. Do not add new specializations casually: vanilla AI and
  manufacturing code uses identity comparisons against these singleton types.
- A scoped `produceItem` transpiler wraps the vanilla bot spawn. Only the
  reinforced workshop marks its output. A conditional weak table holds the
  transient marker; optional `tweaks-reinforced-robot` metadata saves it.
  The load prefix establishes identity before vanilla creates the model.
- The `Character.decayIndicator` prefix halves ordinary condition and
  integrity decreases for marked bots only. Full depletion calls (amount
  at least 1) remain unchanged. Do not multiply the persisted integrity
  decay period on load: that would stack the bonus over repeated reloads.
- Ivory plates and a yellow stripe attach to the skinned model's `torso` bone,
  shared by all three vanilla bot rigs. Whole-mesh bounds include tools and
  are unsuitable for sizing shoulder armour; newly spawned world bounds can
  also be stale. Attaching to the renderer does not follow bone animation.
  Inherit the body's layer, remove primitive colliders, and decorate each
  model once, including models rebuilt after location changes.
- Added icons use 64px transparent symbols: vanilla green for building and
  component menus, cyan for patents, and vanilla semiconductor teal for the
  reinforced resource. `Shared/ItemIcons.cs` reuses each reinforced item's
  native icon with a small Control Center shield. Datacenter/rack symbols
  use vanilla `Util.applyColor`; do not put a coloured background behind them.
- Reinforced robot plates use UV swatches from the native Security Console's
  ivory/yellow diffuse and matching normal atlas. The reinforced chip keeps
  the native resource mesh and normal map, with a shield stamped on a private
  copy of `resources_df`. Atlas coordinates were checked against 1.4.2; inspect
  them again after game asset updates. Never modify shared vanilla textures.
  Rack models/materials were explicitly kept at the user's request.

`TechReinforcedRobotics`, `ReinforcedSemiconductors`, `ReinforcementFoundry`,
and `ReinforcedBotWorkshop` are additional persistent type IDs.
`ResourceTypeList.addResource` must register the resource, because generic
`add` alone does not assign the index needed by resource-count arrays.
Inside a list's constructor postfix, use the supplied instance's `mTypeList`
to find existing entries. Calling that same list's static `find`/`getInstance`
recursively constructs it: its singleton is not assigned until the constructor
returns. Component prefab overrides include the `Prefab` prefix, e.g.
`PrefabBotWorkshop`, because the string overload does not add it.

Acquired custom patents also require the mod even after recycling machines.
Do not suggest that recycling buildings alone prepares these saves for
uninstalling; use a save from before the custom content/patent was acquired.

### Player trading fleet

The endgame chain adds `TechOrbitalShipbuilding`, `TechSolidPropellant`,
`RocketParts`, `SolidRocketFuel`, `RocketPartsWorkshop`, `SolidFuelPress`,
and `ModuleTypeTradingPort`. These and `OwnedTradingShip` are persistent type
IDs. Costs, player instructions and initial balance are in `docs/GUIDE.md` and
`docs/features/TradingFleet.md`; current verification is in the plan.

- Ports reuse the size-4 Starport shell but omit `FlagStarport` and
  `FlagLandingPad`, excluding all vanilla arrivals. Their actual draw is 8 kW.
  Owned ships explicitly choose operational custom ports, reserve them through
  native targeters, and wait in orbit if all are unavailable. Guard recycling
  both when showing its button and at confirmation because a return may reserve
  a port while a dialog is open.
- Ships use the six native large merchant prefabs. Save their chosen style;
  do not reroll it during creation of a returning native actor. A durable fleet
  ID is distinct from the current native ship ID. Native actors disappear
  during trips, but the colony fleet record retains cargo and progress.
- `OwnedTradingShip` inherits `MerchantShip` for vanilla carrier compatibility.
  Reverse patches call the exact `LandingShip` behavior without NPC stock,
  automatic delivery, refunds, or departure. Custom factories restore both
  native ship serialization and `Serialization.deserializeSelectable` references
  before carrier interactions load. Do not replace a loaded local actor with
  a new ID; reservations and interactions refer to its native ID.
- `TradingCargo` reserves real resources through `Resource.markForTrading`.
  Only actual arrival consumes a crate and records delivered cargo. Receipts
  preserve type, subtype, condition (`TradeCargo.Durability`) and the distinct
  native durability enum (`NativeDurability`). Cancellation clears reservations
  and returns receipts; it must never destroy a carrier's still-attached crate.
  Paused/unavailable fleet work must not hide ordinary trader hauling.
- Fleet metadata lives in optional `tweaks-trading-fleet` under the colony node.
  Native ship state and presentation remain on each native ship node. The pure
  codec stages writes atomically and rejects invalid/duplicate identities.
  Old saves without fleet metadata start with no ships.
- The deterministic market resolves once when a trading timer ends. Its result
  replaces the export manifest before waiting for a port. Unloading removes one
  receipt per physical spawn and credits pending coins once, after doors open.
  Do not rerun the quote on landing/load or infer payouts from an empty hold.
- `TradingFleetUi` uses native windows, action menus, amount selectors and
  pagination. Draft choices are local until Dispatch validates them; saved
  voyage settings remain fixed while away. Preserve native input exclusion.
- The two-metal rocket-parts recipe needs scoped quantity/delivery checks:
  vanilla treats ingredient lists as sets when deciding whether it can produce.
  The native consumption loop removes one crate for each repeated recipe entry.
- Ship gear/door pose and active/queued animation state persist separately from
  the simulation timer. The runtime build therefore references
  `UnityEngine.AnimationModule.dll` on both platforms.

Use `tests/TradingFleet/README.md` for the retained pure tests and diagnostic
phases. All test helpers remain outside runtime sources and must be removed
from the installed plugin directory after testing. Existing custom patents,
fleet resources and fleet records require the mod even after ports are recycled.

### Nuclear power

Version 1.6.0 adds the 500-coin `TechNuclearFission` patent and persistent
`Uranium`, `NuclearFuelRod`, `FuelRodProcessor`, `ReactorFuelHatch`,
`ModuleTypeUraniumMine`, and `ModuleTypeNuclearPowerPlant` IDs. Follow
`docs/features/NuclearPower.md` for costs and `tests/NuclearPower/README.md`
for the protected runtime diagnostic. The plan records verification limits.

- The mine keeps native `FlagMine` mountain placement/navigation. A scoped
  `findMine` transpiler excludes humans during the native nearest-mine search;
  work-start and restored-interaction guards also reject non-Drillers.
  Uranium output uses native saved mining progress and physical spawn positions,
  with a 600-work-second period and native diminishing multi-worker bonus.
- Fuel rods use normal engineer production in the Processing Plant:
  one uranium plus one metal, 360 work seconds. The reactor's built-in hatch
  uses a native saved resource container and native transformer hauling.
  Its production list is null: native `onBuilt` assumes a nonempty output list.
  Only its `isTransformer` result is overridden for hauling.
- Create a missing hatch in the reactor update after loading has finished,
  never in `onBuilt` during deserialization. Preserve saved component IDs and
  carried-crate references. The hatch cannot be recycled separately and can
  receive rods during an electrical blackout.
- A weak-table state owns active full-power fuel days; optional module metadata
  `tweaks-nuclear-reactor` stores `fuel-days` with invariant round-trip encoding.
  Missing/invalid values grant no fuel. Reserve rods remain real native crates.
  A rod is removed/destroyed once when loaded, then supplies three days.
- Output is 100 kW, derated to half at native low condition. Disabled, critically
  damaged, unfueled or uncooled reactors generate nothing. Cooling demand stays
  at 10 units during a water outage to permit native grid recovery; dropping it
  would oscillate supply. Disabled/unfueled/broken plants have no cooling demand.
  Native condition decay and spare repair handle maintenance.
- Nuclear `ModuleType.calculateCost` returns a fresh copy: native module recycle
  previews mutate returned costs. Never return these types' shared cost table.
  An intact hatch reserve is refunded by native recycling; active partial fuel
  is discarded.
- Mine tint uses a private diffuse copy because native `_Color` updates overwrite
  material tint. The reactor reworks the native water-tank shell and removes
  its liquid insert; simply disabling that child is insufficient during native
  building/model setup. Added containment/trim meshes and material atlases are
  private/cached, and original water tanks remain unchanged.
  Also replace the cloned `MeshComponent` alternate mesh when changing geometry;
  native selection smoothing otherwise resurrects the source tower outline.

## Art direction

The user approved the 1.4.4 item/icon treatment on November 21, 2026 and wants
future additions to follow it. Make new content look like it belongs in
Planetbase. Treat the existing reinforced item icons and semiconductor crate
as the reference for additions; preserve the rack models the user already
likes. This preference applies to future features, not just reinforced robots.

### Icons

- Inspect comparable vanilla icons before designing an addition. Match their
  simple silhouette, line weight, spacing, restrained shading, and transparent
  background. Use 64×64 textures with smooth edges; keep them legible at the
  game's smaller display sizes. Avoid multicolour pixel pictures, opaque
  tiles, and decorative backgrounds that compete with the game's own buttons.
- Follow the category's existing palette: vanilla UI green for buildings and
  components, cyan for patents, and the corresponding resource's colour for
  resource icons. Use `GuiStyles.UiColorMain`, `Util.applyColor`, and
  `ResourceUtil.loadIconColor` where appropriate instead of approximating
  vanilla colours independently.
- For an upgraded version of an existing item, reuse its native symbol and
  add a small, consistent modifier. The reinforcement shield is the current
  example. Keep the base item recognizable and give different items distinct
  symbols; do not reuse one generic upgrade icon for a whole production chain.
- Extend [ItemIcons.cs](src/PlanetbaseTweaks/Shared/ItemIcons.cs) for shared
  icon treatment. Clone or compose icons without changing vanilla textures.
  Compare results beside native icons at 64px and 32px, including enabled and
  disabled menu appearances when applicable.

### Items, models, and materials

- Start from a comparable native model, material, or texture atlas when it
  fits the item. Match its scale, silhouette, surface detail, and finish.
  Prefer a small marking or restrained addition to distinguish an upgrade;
  retain the original item's visual identity and role-specific colours.
- Use native painted metal, ivory panels, dark insets, and small industrial
  accents where the reference equipment uses them. Follow the actual item's
  palette rather than applying those colours indiscriminately. Avoid large
  gold blocks, oversized armour, or bright decoration added just to signal
  that an item is special.
- Keep diffuse and normal maps consistent with the selected UV region.
  Copying a material and replacing only its main texture can leave unrelated
  normal-map detail stretched across a model. The existing rack material is
  retained by user preference; it is not the default material recipe for
  future items.
- Never edit shared game textures, meshes, or materials in place. Clone only
  what needs changing, preserve originals for vanilla items, and reuse cached
  generated assets. Keep resource markings on private atlas copies.
  Recheck atlas coordinates against installed assets after game updates.
- Follow [ReinforcedArt.cs](src/PlanetbaseTweaks/Features/ReinforcedRobots/ReinforcedArt.cs)
  for the marked native resource crate and atlas-based robot trim. Preserve
  animation, layers, selection, and collision behavior when adding geometry.

### Visual acceptance

Inspect the result in the rendered game alongside comparable vanilla content,
at normal play distance as well as close up. Check icons against the actual
HUD/menu background and check animated additions during running simulation.
Use unique screenshot names and preserve useful comparisons under
`build/evidence/`. The [approved icon comparison](build/evidence/ArtStyle/icons-preview.png)
is a local reference; inspect the current game too.

Document what was actually seen and what still needs checking in
`docs/PLAN.md`. Compilation or asset export alone does not establish visual
quality. A new feature does not authorize restyling existing art the user
already approved.

## Patterns for adding content

- Research the installed `Assembly-CSharp.dll` and comparable vanilla types
  before inventing API names. `reference/il/Assembly-CSharp.il` is searchable
  IL, not editable C# source;
  search for class declarations and `end of method Class::method`, then read
  only the relevant range. It may become stale after a game update.
- Use narrowly scoped Harmony patches. `Tweaks.Awake` already calls
  `PatchAll` on this plugin's assembly. Keep the plugin GUID and Harmony ID
  `local.planetbase.tweaks` stable; bump the plugin version for released
  gameplay changes.
- Register new content before build menus and save loading need to find it.
  The existing `ModuleTypeList` constructor postfix adds the component to
  `ComponentTypeList` first, then the module to `ModuleTypeList`.
  `TypeList<T,TList>.add` is accessed with
  `AccessTools.DeclaredMethod` on the constructed generic base type.
- Give added buildings their own types. Avoid changing a vanilla type's
  identity or properties globally when the request is for a new building.
- Vanilla icons and models are not automatically available for a new type
  name. The Datacenter patches `ModuleType.createModel` to request a compatible
  vanilla shell; `ComponentType.createModel` receives a rack template through
  `___mModel`. Other types continue through their original methods.
- Reuse a shell with compatible sizing, doors, corridors, and walkable space.
  Verify placement and selection in-game; a rendered model alone is insufficient.
- Current custom types explicitly implement `Localizable.initStrings()` as a
  no-op so the game's language refresh retains their assigned English names
  and tooltips. Preserve that behavior unless adding real localization.
- Generate Unity objects on the game thread and when their source resources
  exist. Rack templates are inactive under `ComponentType.GroupName`; their
  existing materials use `ResourceList.getInstance().Materials.CorridorOpaque`
  with small textures for color. Preserve that accepted rack implementation;
  follow **Art direction** above when choosing materials for new content.
  Primitive child colliders are removed because placement and selection
  belong to the parent construction.
- Test behavior changes against operational state. The mining patch checks
  `ConstructionComponent.isOperational()` and suppresses vanilla production
  only for `ServerRack`. Do not bypass disabled/power state or run custom
  production on every vanilla component.

## Persistence and economy

**`ModuleTypeDatacenter` and `ServerRack` are save IDs.** The game serializes
type names and looks them up in its registered lists on load. Do not rename
or remove these classes without a deliberate save migration strategy.

Rack progress lives in the game's `mProductionProgress` indicator, which
`ConstructionComponent.serialize/deserialize` already persists.
`RackProgressPatch` initializes it only if its value is invalid; resetting
it unconditionally would discard loaded progress. Prefer existing persisted
state where it fits; if a future mechanic needs extra fields, design and
test persistence explicitly rather than relying on static variables.

Coins use `Resource.addInmaterialResource(new ResourceAmount(coins, payout))`
with the game's `Coins` resource type. Note the API spelling `Inmaterial`.
Completed rack earnings accumulate in `RackPayoutPatch.Earnings`, a
`MiningPayout` ledger. The `Construction.updateAll` postfix settles it only
when the colony day advances, after that update's rack production. Its day
and pending coins persist in optional `tweaks-mining-payout` metadata under
the colony node; old saves start with an empty ledger. Colony creation,
deserialization, and game-state destruction replace the ledger so earnings
cannot leak between colonies. New event or payout paths must avoid replaying
rewards on load. Version 1.5.1 implements this batching; see the plan for its
current installation and runtime-verification status.

Saves containing custom buildings require the mod. For vanilla play, recycle
all Datacenters and save to a new slot before uninstalling, or use a save from
before they were built. Do not promise that deleting the plugin converts saves;
the uninstaller does not edit them.

## Installation ownership

The installation records are in the game's BepInEx directory:

- `.planetbase-tweaks-install`: loader ownership, override ownership, plugin hash.
- `.planetbase-tweaks-files`: checksums and relative paths of owned loader files.

Use `./install.sh` to update the playable copy. Manually copying a new DLL into
`plugins` leaves the recorded hash stale, causing later install/uninstall
operations to treat the file as unrecognized. Investigate such a mismatch;
do not bypass it by deleting arbitrary files.

`./update.sh` / `update.cmd` pull the current branch's upstream before using the
installer. They require a clean Git clone and a closed game. Successful updates
append `source_revision` to the install record; both revision and actual DLL
hash must match to skip installation. An absent/stale revision retries installation
even after an earlier successful pull followed by a failed build. Use the normal
installer for local edits without pulling. Test updater changes with
`tests/test_updates.py` (local remotes, no real game or GitHub access).

Keep the installer's pinned loader version, download checksum verification,
and preservation of unrelated files. Uninstallation keeps other plugins'
loader/override, modified files, and generated logs/config. Repeated installs
and uninstall/reinstall have been tested; recheck those flows if changing
the scripts. Avoid deleting the entire BepInEx directory or Proton prefix.

`build/legacy/PlanetbaseModProof.dll` is an obsolete local build artifact, not a
required plugin. The earlier frame-rate proof was superseded by the landing
skip. Do not install everything from `build/` or revive temporary harnesses
as part of normal play.

## Validation and troubleshooting

Use [docs/TESTING.md](docs/TESTING.md) for the complete testing procedure.
It documents the game-owned coroutine pattern, BepInEx dependency ordering,
loading-screen input, end-of-frame saves/screenshots, and attribute-based
save metadata so future agents can reuse the working approach.

For gameplay changes, use this checklist as applicable:

1. Build successfully and install with the game closed.
2. Launch from Steam with the user's existing options. Check the loader log
   for the expected plugin version and game log for `GameStateTitle`.
   A build or successful plugin load does not establish that a feature works.
3. Use a disposable colony and protect existing saves, profile, settings,
   and autosaves before any harness that starts games or saves automatically.
   Use a dedicated test save; restore anything the harness changed.
4. Exercise the feature's actual unlock/menu/placement flow, costs, and
   simulation behavior. For production, check power draw, disabled state,
   outages, payouts, and bounded variation.
5. Save partway through progress, fully restart, reload, and verify progress
   and balance with no duplicate reward. Check existing saves still load.
6. Recheck the Esc landing skip if touching shared updates, input, or startup.
7. Remove temporary test plugins and their sources/changes, and clean up only
   the saves known to be created for that test. Confirm a normal launch loads
   only the intended plugins, preserving any unrelated user mods.
8. Record what was verified, what was inferred, and what still needs visual
   or player confirmation in `docs/PLAN.md`.

Historical verification:

- November 20 Factory layout: 1.4.3 replaces the custom placement filter with
  native `LayoutType.Cross`. Exactly four usable bays passed in a copied
  existing Datacenter with three connections and a rotated fixture with a
  corridor. All four racks were placed in each; a fifth was rejected.
  Nine fixture racks, including a legacy off-grid rack, retained IDs,
  positions, and mining progress across restart. Clear captures show the
  four quarters and central aisle. Player data matched backups and
  diagnostics were removed. Both test exits dumped natively after quitting;
  physical mouse input and other feature regression suites were not rerun.
- November 20 rack grid: 1.4.1 compiled and installed. Controlled real
  placement calls verified rotated rows/columns, same-cell snapping,
  occupied-cell rejection, and negative coordinates. Five racks retained
  IDs, positions (including one off-grid), and partial mining after a full
  restart. A copy of `save8.sav` supported new grid placement in its existing
  Datacenter. The old-save test dumped natively after application/input
  shutdown; new/reload did not. Roofs obscured captures, so row appearance
  and physical mouse input still need player confirmation. Player files
  matched backups; diagnostics were removed; normal 1.4.1 launch reached title.
- November 15: loader setup and reversible install flows; landing completion
  and crew readiness verified from logs. Fullscreen captures were black,
  so that session did not establish visual correctness.
- November 18: the recorded disposable Datacenter test verified Factory
  unlock, placement of two racks, total rack draw of 4 kW plus the building's
  3 kW, outage/disable behavior, trade balance and partial progress after
  restart, all five daily rates over 20 simulated days, and the Esc skip.
  A final regular launch loaded only the finished plugin and reached the title.
- November 19 documentation review: source, scripts, installed loader log,
  and game log were inspected. The game log also contains a native crash
  dump after title-state entries; its cause was not investigated here.
  Treat that separately from the completed feature tests and inspect fresh
  logs before attributing a later crash to the mod.
- November 19 folder reorganization: real compilation, unchanged-source
  comparison across all 16 classes, shell syntax, Markdown links, and five
  isolated script integration tests passed. Gameplay was not rerun.
- November 19 telescope countdown: 1.3.0 compiled and passed the five script
  checks. A disposable runtime harness verified detection/misses, pause/2x,
  message dismissal, all three event starts, delayed solar flares, and
  detection persistence across a full restart. A copied existing save loaded.
  A game-generated 3840x2160 capture established the panel's placement and
  readability. Player files matched backups and the temporary plugin was
  removed. Native shutdown crash dumps also occurred after automated exits.
- November 19 reinforced robotics: 1.4.0 compiled and was installed using
  the ownership-preserving installer. Disposable colony checks covered
  patent stock/delivery, locked/unlocked edit menus, valid placement, inputs,
  production of all three bot roles, disable/power/staffing pauses, the
  ordinary workshop, shared bot limits, actual wear, and normal repair.
  A fresh process restored patent, robot identity, condition/integrity,
  partial assembly, and all four inputs without stacking durability or
  duplicating robots. A copied existing `save3.sav` loaded unchanged.
  Unique paused/running/later captures confirmed normal head/tool animation
  and caught bulky/incorrectly attached prototype armour. The final plates
  follow the torso bone. See the plan for scope and remaining play-balance
  limits; the full countdown and Datacenter regression suites were not rerun.
  Player files matched their pre-test hashes; diagnostic files were removed.
  The final regular launch loaded only 1.4.0 and reached the title.

Diagnostic plugins should drive tests through Harmony callbacks or a
game-owned coroutine host. `GameManager`'s constructor destroys untagged root
GameObjects, including the normal BepInEx manager, so relying on a plugin's
`Update()` can silently stop after startup. The playable plugin uses Harmony
patches and does not require that object to survive. Loading a colony also
waits for `Input.anyKey` before `onStartUpdating`. Run automatic `saveGame`
calls at the end of a rendered frame: its screenshot capture otherwise
raises `ReadPixels ... not inside drawing frame`. These are harness
constraints, not changes to the user's launch settings or loader config.

`tests/ReinforcedRobots/RuntimeChecks.cs` is a retained, separately compiled
diagnostic plugin; it is never part of the playable installation. Its
`new`, `reload`, and `old` phases require protected player data and a scratch
path as described in the testing runbook. Do not claim historical tests were
rerun merely because their outcomes appear in `docs/PLAN.md`. Compile and
install diagnostics explicitly, and remove them afterward.
A launch stuck before the title may be a
Proton/graphics issue; first confirm the known launch options and loader
architecture. If captures remain black, use logs and in-game assertions and
state the visual limitation.

Do not replace `Assembly-CSharp.dll`, patch game executables on disk, switch
to an IL2CPP/x64/Linux loader, install a new .NET runtime, or replace the
working Proton build as a routine first step. The existing Mono/Harmony path
already supports added modules and components. These alternatives have not
been established as necessary or tested by this project.

Keep player instructions in `README.md`, plans and dated outcomes in `docs/PLAN.md`,
and reusable engineering discoveries in this file. Update the relevant
documents when behavior, scripts, save compatibility, or verified assumptions
change.
