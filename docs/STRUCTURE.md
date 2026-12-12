# Project layout

Organize code by playable feature. Keep the root small so the player can find
the install/uninstall commands, README, and agent instructions immediately.

```text
planetbaseMods/
├── AGENTS.md
├── README.md
├── build.sh                         # convenient entry points
├── install.sh
├── uninstall.sh
├── update.sh                        # pull, build and install from Git
├── build.cmd                        # Windows entry points (PowerShell 5.1)
├── install.cmd
├── uninstall.cmd
├── update.cmd
├── src/
│   └── PlanetbaseTweaks/
│       ├── Plugin.cs                # BepInEx entry point and Harmony setup
│       ├── Shared/
│       │   ├── ItemIcons.cs          # native-style symbols and reinforcement badges
│       │   └── ProductionPanel.cs    # separate storage row for four-input workshops
│       └── Features/
│           ├── ColonyStats/         # F2 resource visibility
│           ├── Help/                # native help topics and contextual selection links
│           ├── OxygenUpgrades/      # generator levels, hauling, construction, utilities and UI
│           ├── PauseSettings/       # native settings and controls over a paused colony
│           ├── Performance/         # distance-based dome and small-object shadows
│           ├── Sports/              # Multi-Dome equipment, fitness, animation, games and UI
│           ├── TwinAirlock/         # two native pressure cycles, chamber art and saved lanes
│           ├── TradingFleet/        # ports, production, native ships, cargo, market, UI and saves
│           ├── NuclearPower/        # uranium, rods, reactor cooling/fuel, native art and saves
│           ├── IntroSkip/
│           │   └── IntroSkip.cs
│           ├── HazardCountdown/
│           │   └── HazardCountdown.cs
│           ├── ReinforcedRobots/
│           │   ├── ReinforcedTypes.cs
│           │   ├── ReinforcedPatches.cs
│           │   ├── ReinforcedRobots.cs
│           │   └── ReinforcedArt.cs
│           └── Datacenter/
│               ├── DatacenterTypes.cs
│               ├── DatacenterPatches.cs
│               ├── DatacenterArt.cs
│               ├── Mining.cs
│               └── MiningPayout.cs  # saved colony-wide daily payout
├── scripts/
│   ├── build.sh                     # actual script implementations
│   ├── install.sh
│   ├── uninstall.sh
│   ├── update.sh
│   ├── build.ps1
│   ├── install.ps1
│   ├── uninstall.ps1
│   ├── update.ps1
│   ├── steam-common.sh              # Linux Steam libraries, game and Proton paths
│   └── windows-common.ps1           # Windows build, discovery, ownership
├── docs/
│   ├── GUIDE.md                     # player reference, costs and advanced setup
│   ├── images/                      # optimized gameplay and VR previews for GitHub
│   ├── PLAN.md                      # plans and dated validation outcomes
│   ├── TESTING.md                   # runtime testing recipes and known traps
│   └── STRUCTURE.md                 # this guide and growth conventions
├── tests/
│   ├── OxygenUpgrades/             # deliveries, builder timing, cancellation and save/reload
│   ├── Performance/                # protected day/night frame timings and shadow checks
│   ├── Sports/                     # workouts, broadcasts, competitions and reloads
│   ├── TwinAirlock/                # protected concurrency, native behavior and reload checks
│   ├── README.md                    # test/harness conventions
│   ├── Datacenter/                  # daily mining ledger/save and runtime checks
│   ├── TradingFleet/               # pure market/save tests and separate runtime diagnostic
│   ├── NuclearPower/               # protected gameplay, reload, logistics and art diagnostic
│   ├── ReinforcedRobots/
│   │   └── RuntimeChecks.cs          # explicitly compiled diagnostic plugin
│   ├── test_scripts.py              # isolated Linux script checks
│   ├── test_updates.py              # local Git remotes and updater checks
│   ├── test_windows_scripts.py      # runs PowerShell fixtures when available
│   └── windows_scripts.Tests.ps1    # disposable Windows script checks
├── reference/
│   ├── README.md
│   └── il/                          # generated local reference; ignored
│       └── Assembly-CSharp.il
└── build/                           # generated artifacts; ignored
    ├── PlanetbaseTweaks.dll
    └── legacy/
        └── PlanetbaseModProof.dll   # obsolete proof; never install
```

## Adding another feature

1. Create `src/PlanetbaseTweaks/Features/<FeatureName>/`.
2. Keep that feature's type definitions, patches, behavior, and generated art
   together. Start with a small number of files; split a file when it develops
   distinct responsibilities. The Datacenter is an example, not a mandatory
   four-file template.
3. All `.cs` files under `src/PlanetbaseTweaks/` are automatically compiled,
   recursively and in a stable sorted order. A new source file needs no build
   script entry. Keep extra assembly references in sync between
   `scripts/build.sh` and `Invoke-TweaksBuild` in `scripts/windows-common.ps1`.
4. Harmony patches are discovered by the existing `PatchAll` call in
   `Plugin.cs`; a feature does not need its own plugin or loader.
5. Add any feature-specific design notes under `docs/features/<FeatureName>.md`
   when needed, and record planned work and test outcomes in `docs/PLAN.md`.
6. Keep helpers local to their feature until multiple features actually use
   them. Add `src/PlanetbaseTweaks/Shared/` for shared code when there is a real
   caller; avoid a general-purpose dumping ground.
7. Give new player-facing mechanics a topic in `Features/Help/TweaksHelp.cs`.
   Use short build tooltips, put operating instructions in the topic, and
   set `mHelpId` on feature windows to expose the game's **?** button.

All existing classes retain the `PlanetbaseTweaks` namespace and their original
names. Folder moves do not justify renaming persistent types such as
`ModuleTypeDatacenter` and `ServerRack`. New feature namespaces are optional;
choose stable names before releasing persistent content.

## Other kinds of files

The independent experimental VR mod lives under `vr/`, with its own `src/`,
assets, pinned dependency list and build/install/launch/uninstall commands.
It compiles to `build/vr/PlanetbaseVR.dll`; nothing under `vr/src/` is included
in Planetbase Tweaks. See [its instructions](../vr/README.md). Its separate
diagnostic belongs under `tests/VR/`.

- **Player-facing documentation:** Keep quick setup in `README.md` and
  `vr/README.md`, and detailed Tweaks mechanics in `docs/GUIDE.md`. Keep
  reusable AI guidance in root `AGENTS.md`, which points to the current layout.
- **Scripts:** implementation changes go in `scripts/`; root `.sh` and `.cmd`
  commands delegate there and work from any current directory. Windows
  scripts target Windows PowerShell 5.1; avoid syntax requiring PowerShell 7.
- **Tests:** keep test source, harnesses, and test instructions under `tests/`,
  outside the recursively compiled runtime source tree. See `tests/README.md`.
- **Game research:** put local generated disassembly under `reference/il/`.
  Keep findings worth preserving in Markdown, not in edited disassembly.
  Do not commit or distribute the game's assemblies or full disassembly.
- **Build output:** only `build/PlanetbaseTweaks.dll` is the release plugin.
  Do not copy every DLL from `build/` into the game.
- **Future external assets:** create `assets/<FeatureName>/` when a feature
  needs real image/model/audio files. Currently art is generated by C#.
  External assets need an explicit loading and packaging strategy; putting a
  file in `assets/` alone does not install or embed it.
- **Scratch work:** use a task-specific temporary directory for experiments,
  copied saves, or one-off dumps. Keep reproducible tools in `scripts/` and
  useful test harness source in `tests/`; avoid cluttering the root.

## Migration notes

The November 19, 2026 reorganization split `PlanetbaseTweaks.cs` into the plugin
entry point and IntroSkip feature. It split `Datacenter.cs` into type
definitions, registration/model/progress patches, and mining behavior. Class
names, namespaces, patch targets, and gameplay code were preserved.

The old root `PLAN.md` is now `docs/PLAN.md`; the old `out` disassembly is
`reference/il/Assembly-CSharp.il`. The empty `test/` directory became `tests/`.
The player commands remain `./build.sh`, `./install.sh`, and `./uninstall.sh`.
`./update.sh` and `update.cmd` additionally pull the branch's upstream and
install the current revision. Successful updates add `source_revision` to the
normal install record; the DLL hash must also match before a rebuild is skipped.
The normal installer rewrites this record, so a later update synchronizes it again.
