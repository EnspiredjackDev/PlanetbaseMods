# Planetbase Mods: agent guide

## Start here

- Check `git status` and preserve unrelated changes. Read the relevant source
  and docs before editing; verify the installed game and logs before relying
  on a past test result.
- [README](README.md) covers setup, the [player guide](docs/GUIDE.md) covers
  mechanics and save compatibility, and the [project layout](docs/STRUCTURE.md)
  covers source and asset placement. Keep dated results and known limits in
  the ignored local plan (`docs/PLAN.local.md`), not here.
- Tweaks and [experimental VR](vr/README.md) have separate builds and
  installers. Keep a focused change in the mod it affects.
- Follow the [testing runbook](docs/TESTING.md) before any runtime test.
  Preserve an active game session. Use a disposable colony, protect player
  data, remove diagnostics afterward, and confirm a normal Steam launch.
  Test the changed behavior, not just plugin startup. Documentation changes
  do not need a game launch.

## Build and installation

- Use the root build commands to compile without installing. Use the regular
  installer for local edits, not the updater, which pulls from Git first.
  Keep the game closed for installs, removals and automated test launches.
- Use the shared Steam discovery helpers in [Linux](scripts/steam-common.sh)
  and [Windows](scripts/windows-common.ps1). Use path overrides for custom
  installs rather than hard-coding a home directory or Steam library.
- Planetbase is a 32-bit Windows Unity Mono game, even on a 64-bit OS. Keep
  the pinned BepInEx x86 loader and checksum verification. Linux builds use
  Proton's Wine Mono compiler; Windows scripts target PowerShell 5.1 and the
  .NET Framework compiler. Keep the two runtime reference lists in sync.
- Preserve existing Steam launch options. The Linux installer manages the
  Planetbase prefix's `HKCU\Software\Wine\DllOverrides` entry for `winhttp`
  (`native,builtin`). Do not use a global override, replace game assemblies,
  or switch loader/runtime as a routine fix.
- Do not copy the playable DLL into `plugins` by hand: that leaves the
  recorded hash stale. Preserve the `.planetbase-tweaks-install` and
  `.planetbase-tweaks-files` ownership checks, other mods, modified files,
  logs and settings. Never copy ownership records between platforms.
  The updater must match both `source_revision` and the installed DLL hash
  before skipping installation.

## Game integration and saves

- Put new Tweaks content under `src/PlanetbaseTweaks/Features/<FeatureName>/`
  and diagnostics under `tests/`. Use scoped Harmony patches and the existing
  `PatchAll` entry point. Keep `local.planetbase.tweaks` stable and bump the
  plugin version for released gameplay changes.
- Confirm native API behavior against the installed assemblies or
  [local IL reference](reference/README.md). Register custom types before
  menus and save loading need them. In list constructor postfixes, use the
  supplied instance rather than calling its singleton accessor recursively.
  Use `ResourceTypeList.addResource` to assign resource indices.
- Give new buildings their own types rather than changing vanilla types
  globally. Preserve serialized type names and native object IDs. Prefer
  native save fields where they fit; make new metadata optional and verify
  partial progress after a full restart without duplicate rewards.
  Uninstalling does not convert saves with custom content.
- Preserve a few easy-to-miss native contracts when touching these features:
  - **Landing skip:** `IntroCinemetic` is the game's spelling. Advance normal
    ship updates through landing and crew spawn; don't just close the camera
    sequence. Recheck Esc when changing shared startup or input.
  - **Datacenter:** keep the Factory cross layout and all four bays; don't
    move saved racks. The size multiplier turns raw `-2000` into 3 kW.
    Preserve saved rack progress and the single colony-wide payout after the
    day advances.
  - **Hazards:** reveal countdowns only after the native detection succeeds;
    never infer detection from the timer. A solar flare's timer is its
    earliest arrival, not a guarantee.
  - **Reinforced robots:** retain the vanilla bot role singletons, restore
    identity before model creation, and don't stack wear reduction on load.
    Armour attaches to the skinned `torso` bone, not the renderer.
  - **Oxygen upgrades:** keep the generator built while native workers haul
    and complete the order. Rebuild demand after load's `onBuilt`; consume
    stowed crates only on completion and refresh both utility grid caches.
  - **Twin Airlock:** retain native interactions and per-chamber bookings.
    Keep the tagged shell pieces directly under the native model root or
    staged construction becomes invisible. Clear sampled native door
    meshes, not just their renderers; keep custom pieces on layer 11 and
    walking points within the native corridor.
  - **Trading fleet:** keep the fleet ID distinct from the native ship ID;
    retain the latter on load for carrier references. Count cargo on physical
    arrival, leave attached crates alone on cancellation, and resolve the
    market and pay out only once. See the [fleet diagnostic](tests/TradingFleet/README.md).
  - **Nuclear power:** recover missing hatches only after load, not in
    `onBuilt`. Retain cooling demand during an outage so the water grid can
    recover. Return fresh costs for recycle previews. See the
    [nuclear diagnostic](tests/NuclearPower/README.md).

## Art direction

- Match comparable vanilla art before making something new. The
  [reinforced items](src/PlanetbaseTweaks/Features/ReinforcedRobots/ReinforcedArt.cs)
  are the reference for subtle upgrades. Leave existing art alone unless the
  task calls for changing it.
- Use simple 64px icons with transparent backgrounds: native UI green for
  construction, cyan for patents, and the native resource colour for items.
  Reuse [ItemIcons](src/PlanetbaseTweaks/Shared/ItemIcons.cs) for consistent
  modifiers, and check legibility at actual in-game sizes.
- Reuse compatible native shells and materials. Clone changed textures,
  meshes or materials; keep diffuse and normal maps matched and cache
  generated assets. Preserve navigation, animation, selection and collision.
- Inspect the rendered game alongside vanilla content at normal play
  distance and close up. Record what you actually saw in the plan; a build
  or an asset export is not visual validation.
