# Planetbase Tweaks player guide

[Install Tweaks](../README.md#install-planetbase-tweaks) · [Planetbase VR](../vr/README.md) · [Save compatibility](#save-compatibility)

## Choosing features

From the **main menu → Settings → Planetbase Tweaks**, click **On** or
**Off** beside Twin Airlock, Oxygen Upgrades, Fitness and Colony Games,
Datacenter, Reinforced Robots, Trading Fleet, Nuclear Power or Telescope
Countdowns. All start enabled. Choices are saved automatically across
colonies and apply when starting or loading a game. They are not available
from the pause menu.

Disabled content disappears from build and edit menus, patents, trader
offers and help. Existing items stay in your colony. **Continue** and
**Load Game** check the save first. If it uses disabled features, choose
**Load anyway** or **Cancel** to stay on the menu and change your settings.
Custom structures and equipment stop working;
upgraded oxygen generators and reinforced bots keep their vanilla functions
without bonuses. Disabling countdowns keeps the game's own hazard alerts.

**Check your colony's power, oxygen and airlock access before continuing.**
To restore a feature, return to the main menu, turn it on and reload.
Keep a separate save before experimenting. Turning features off does not
make a modded save compatible with an unmodified game.

## Everyday controls and performance

In a colony, open **Help → Planetbase Tweaks** for a guide to the mod. The
**?** button on custom buildings and feature windows opens the relevant topic.

Press **Esc** during the new-game colony ship landing to finish the landing and
enter gameplay. The normal ship and crew setup still runs.

**F2 → Resources** hides Uranium, Nuclear Fuel Rods, Reinforced Semiconductors,
Rocket Parts and Solid Rocket Fuel until you have stock of that item or unlock
its production patent. Once unlocked, the item stays visible even at zero
unless its feature is off, in which case only existing stock is shown.

During play, press **Esc → Settings** to change graphics, volume, language or
controls without leaving your colony. **Back** returns to the pause menu.
Changes use the same settings as the main menu and apply across colonies.
**SFX Volume** adjusts sounds already playing, including looping machinery,
without restarting them or changing music volume.

**Settings → Shadow Distance** is available from the main menu and while
paused. It is grayed out below **Ultra** and remembers your choice. Drag left
for better performance in large colonies or right for more detail. The range
is 30–180 world units, with the previous cutoff of **90** as the default.
Move all the way right to **Original** to remove the mod's limits.

As you zoom out,
shadows from distant dome lights fade away. Crates, props, indoor characters
and equipment also stop casting shadows from the main light at long range.
The lights stay on, objects keep their usual draw distances, and full shadow
detail returns as you move closer, even while paused. This leaves simulation
speed, gameplay and saves unchanged.

## Twin Airlock

Choose **Build Interior → Twin Airlock** for two independent pressure chambers,
separated by a central bulkhead. Each interior door slides open from the centre.
Two people can pass at the same time, including
in opposite directions; additional people queue normally. It costs **3 metal
and 3 bioplastic**—2 more of each than the regular Airlock—and keeps the regular
airlock's power draw and cycle times. Like the regular Airlock, it keeps its
full roof when **Show Tops** is off. No patent is needed.
This is a separate building option; existing Airlocks stay as they are.
Chamber assignments and journeys in progress survive saving and reloading.
Saves containing a Twin Airlock require the mod.

## Oxygen upgrades

**Oxygen generator upgrades** unlock at 100 colonists. Select a finished
generator, including one in an existing save, and click the **O₂** action.
The window shows just the next level, its capacity, power and water use,
and the materials required. Click **Upgrade to level …** even if supplies
are short. Colonists and carrier bots bring crates as they become available.
After the last delivery an **Engineer or Constructor bot** comes inside to
install the upgrade. Levels 1–4 take **15, 20, 25 and 30 seconds** of work
at normal speed, plus any wait for a builder. The generator keeps running
at its existing capacity until installation finishes.

Reopen **O₂** to check deliveries, the builder and installation progress.
**Cancel upgrade** releases delivered supplies and discards unfinished work.
Closing the window leaves the order active. Each generator can have one
upgrade underway. Partial deliveries and construction progress survive
saving and reloading, and a replacement builder can continue interrupted work.

| Level | Small capacity | Small cost | Large capacity | Large cost |
| --- | ---: | ---: | ---: | ---: |
| Original | 20 people | — | 30 people | — |
| 1 | 30 | 3 / 2 / 1 | 45 | 5 / 3 / 2 |
| 2 | 40 | 6 / 4 / 2 | 60 | 10 / 6 / 4 |
| 3 | 50 | 12 / 8 / 4 | 80 | 20 / 12 / 8 |
| 4 | 60 | 24 / 16 / 8 | 100 | 40 / 24 / 16 |

Costs are **metal / bioplastic / semiconductors** for each step. No coins
are required. **Available** estimates free loose and stored crates. It
excludes supplies already assigned to jobs, carried, inside machines or
marked for trade. Recycling releases pending deliveries and loses installed
upgrades.

Allow **1 kW and 1 water unit per 20 people** of rated capacity. A fully
upgraded small generator needs 3 of each and a large one needs 5 of each.
Oxygen still flows through open corridors, so start with the generator
closest to the crowded rooms. Upgrades persist per building. Keep the mod
installed to retain the extra capacity and keep a separate pre-upgrade save.

## Fitness and Colony Games

Use **Multi-Dome → Edit** to equip a gym. Existing treadmills and exercise
bars train colonists too. Idle colonists can volunteer even at full morale.
Select a colonist and click the **treadmill icon** to see fitness, training
time, skills and championship wins. At 20, 50 and 75 fitness, walking and work
speed increase by 5%, 10% and 15%. Athletic colonists also lose sleep 15%
more slowly. Fitness and skills fade by 5 points per colony day. Colonists
without training keep their normal abilities.

| Equipment | Metal | Bioplastic | Chips | kW | Use |
| --- | ---: | ---: | ---: | ---: | --- |
| Yoga Mat | 0 | 1 | 0 | 0 | Endurance and morale |
| Punching Bag | 1 | 1 | 0 | 0 | Strength and rapid morale recovery |
| Weight Bench | 2 | 1 | 0 | 0 | Faster strength training |
| Exercise Bike | 1 | 2 | 0 | 0 | Cardio and endurance |
| Climbing Wall | 3 | 2 | 1 | 1 | All three skills |
| Sports Terminal | 1 | 1 | 1 | 1 | Host competitions and view results |
| Gravity Training Chamber | 4 | 3 | 2 | 5 | Double training gain across all skills |

The mat and bag fit the small dome. The other additions require a medium or
large dome. The Gravity Training Chamber requires the **Advanced Sports
Science** patent from a trader (750 coins base value before commission).

Build a **Sports Terminal** and colonists automatically organize a one-day
competition at the next dawn. After the two-day cooldown, they rotate to
the next eligible sport at dawn. If no dome qualifies, they retry next dawn.
Use **Sports Terminal → trophy** to start a meet yourself when available or
toggle **Auto-schedule** for the whole colony. It defaults to on,
including in older saves. Turning it off leaves the current meet alone.

Build two treadmills for running, two weight benches for weightlifting or two walls
for climbing in the same dome. For the **Colony Olympics**, put one of each
and the terminal in a large dome. One meet can run at a time. Disabling the
terminal pauses it and recycling it cancels the meet.

Colonists qualify by spending 15 simulation seconds on event equipment in
that dome. Fitness, the relevant skill and up to 60 seconds of event training
determine the podium. With at least two entrants, the winner earns a permanent
title and every colonist gains 10 percentage points of morale, up to full.
Allow two days between meets. During a live meet, bar and canteen video screens
show the event and its progress. Spectators recover morale twice as fast.

Older colonies start untrained. **Keep the mod installed for saves containing
new gym equipment or the patent.** Keep a separate pre-upgrade save for vanilla.

## Telescope warnings

When a telescope detects a **sandstorm, blizzard, or solar flare**, a
**Telescope Warnings** panel stays below the top-left colony stats until the
hazard starts. It shows minutes and seconds at your current game speed and
turns red for the final 30 seconds. Pausing freezes the countdown and shows
the remaining time at normal speed.

Solar flares show an **earliest** arrival because the game can postpone them
until morning or until another hazard finishes; the panel explains when
they are waiting. Detected warnings survive saving and reloading, even if
the original notification has disappeared. Existing saves start tracking
from the next successful telescope warning.

## Datacenter

Build a **Factory** to unlock the **Datacenter** in **Build Interior**. Build
the Datacenter, then use its **Edit** menu to add **Server Racks**. New racks
use the Factory's cross layout: **four rack bays**, one in each quarter,
with a clear **+ shaped aisle** between them.
Racks already in a save keep their existing positions.

| Item | Metal | Bioplastic | Semiconductors | Power draw |
| --- | ---: | ---: | ---: | ---: |
| Datacenter | 12 | 10 | 4 | 3 kW |
| Server Rack | 4 | 2 | 5 | 2 kW |

Each rack earns **18-22 trade coins** per full in-game day of powered
operation. Completed mining cycles from all Datacenters are added together
and paid into the colony's normal trade balance **once at the end of the
colony day**, with one notification showing the total. Days with no completed
cycles produce no notification.
Mining pauses when the rack or Datacenter is disabled or loses power. The
rack's mining bar, earnings awaiting day end, and paid coins persist in the
game's save.

## Reinforced robots

Buy the **Reinforced Robotics** patent from a trading ship (800 coins base
value, plus the trader's commission) to unlock an endgame robot production
chain:

1. **Factory → Edit → Reinforcement Foundry:** an engineer combines
   **1 semiconductor + 1 metal → 1 reinforced semiconductor**.
2. **Robotics Facility → Edit → Reinforced Bot Workshop:** choose a Carrier,
   Constructor, or Driller. Each robot consumes **1 metal + 1 bioplastic +
   1 semiconductor + 1 reinforced semiconductor**. Constructor and Driller
   bots also require their normal patents.

Reinforced robots have twin raised ivory guards with black-edged yellow bands
across the top. Their selection panel says “Reinforced”. Their repairable condition and
permanent integrity wear **half as fast**, giving twice the expected lifespan.
They retain their normal jobs, speeds, and repairs; existing robots stay as
they are. Damage from storms and solar flares is also halved, but they still
need protection and can be destroyed.

**F2 → Colony Stats** shows **normal / reinforced** counts for Carriers,
Constructors and Drillers once you own the Reinforced Robotics patent or
have a reinforced bot. The bot total still includes both kinds.

A small shield identifies reinforced items.

| Machine | Metal | Bioplastic | Semiconductors | Power draw |
| --- | ---: | ---: | ---: | ---: |
| Reinforcement Foundry | 2 | 1 | 1 | 1 kW |
| Reinforced Bot Workshop | 4 | 2 | 2 | 4 kW |

The foundry needs 180 seconds of engineer work per chip. Bot assembly needs
630 seconds, 50% longer than the normal workshop, plus the chip's production.
These are simulation seconds before the engineer's work-speed modifiers.
Counting the reinforced chip's ingredients, each robot costs **2 metal,
1 bioplastic, and 2 semiconductors** overall. Disabled, unstaffed, or unpowered
machines pause production. Patent ownership, materials, robot reinforcement,
and partial production persist across saves.

## Trading fleet

1. Buy **Orbital Shipbuilding** (1,600 coins base value) and **Solid Propellant**
   (1,200), plus the visiting merchant's usual commission.
2. In a **Factory**, build a **Rocket Parts Workshop** and **Solid Fuel Press**.
   Engineers make parts from **2 metal + 1 semiconductor + 1 bioplastic**, and
   fuel from **1 metal + 1 bioplastic + 1 medicinal plant**.
3. After building a **Starport**, build a **Trading Port** from Build Exterior.
   Select it and choose **Manage fleet → Shipbuilding**. A ship needs
   **12 rocket parts + 10 metal + 6 bioplastic + 8 semiconductors** and two
   powered colony days of assembly after the materials arrive.
4. In **Manage fleet**, select a completed ship and choose up to **30 export
   units**, **1–6 fuel**, and **0–50% selling commission**. Each fuel unit funds
   one colony day of trading. Higher commission earns more per sold unit but
   reduces the chance of selling it. Unsold cargo comes home.
5. Other colonies pay in coins, goods, or both. In **Preferred returns**, choose
   which goods your trader should seek out. What they bring home depends on
   what other colonies have to offer. Each imported
   unit costs its normal value plus 15%, paid from the sale proceeds.
6. Choose **Dispatch**. Colonists and carrier bots haul the requested goods and
   fuel to the ship. Loading can be cancelled; delivered goods are returned.
   The ship launches when loading finishes and the port is operational.
7. On landing, coins are credited automatically. Open **Manifest / unload**
   to unload a stack or **Unload all**. Everything left aboard counts toward
   the 30-unit limit and is offered for sale on the next dispatch. You can
   send it straight back with just fuel. Cancelling refunds only new deliveries.

Voyages already ordered in older saves finish under their original buying
terms. New dispatches use barter.

| Fleet building | Metal | Bioplastic | Semiconductors | Power |
| --- | ---: | ---: | ---: | ---: |
| Trading Port | 30 | 20 | 12 | 8 kW |
| Rocket Parts Workshop | 6 | 4 | 3 | 3 kW |
| Solid Fuel Press | 4 | 4 | 2 | 2 kW |

Parts take 360 engineer-work seconds; fuel takes 240, before work-speed
modifiers. Assembly and loading pause when the port is disabled or unpowered.
Your ships use only Trading Ports and may return to a different available port.
If no operational port is free, they wait in orbit with their goods and coins.
Ordinary visiting ships keep using the regular landing pads and Starports.
Landing and departure wait for disasters to clear.

The fleet, cargo, assembly progress, voyage timers, and market outcomes persist
across saves. Reloading does not reroll a voyage or pay its proceeds again.
Select any Trading Port to inspect all ships, including those away trading.
Recipes and market rates are an initial endgame balance pass.
Fuel is spent on every voyage; small or low-value loads may not cover its cost.

## Nuclear power

1. Buy the **Nuclear Fission** patent from a trader: **500 coins base value**,
   plus commission. You will also need Driller bots, bought or built through
   their existing technology.
2. After building a **Robotics Facility**, place a **Uranium Mine** on a
   mountain through Build Exterior. **Only Driller bots** work there.
   It produces only uranium, at one quarter the ordinary mine's work rate.
   Its muted green paint and roof radiation sign distinguish it from a Mine.
3. In a **Processing Plant → Edit**, build a **Fuel Rod Processor**.
   An engineer combines **1 uranium + 1 metal → 1 nuclear fuel rod** in
   360 work seconds, before work-speed modifiers.
4. After building a **Factory**, build a **Nuclear Power Plant** outside.
   Connect it to the colony grid and provide **10 water units** of cooling
   capacity. Colonists and carrier bots automatically deliver rods to its
   included fuel hatch, which holds one reserve rod.
5. A healthy plant supplies **100 kW**, day and night, in any weather.
   One rod lasts **three full-power colony days**. The plant wears and needs
   **spares**, repaired normally by engineers or Constructor bots.

| Nuclear building | Metal | Bioplastic | Semiconductors | Power |
| --- | ---: | ---: | ---: | ---: |
| Uranium Mine | 16 | 6 | 6 | 6 kW consumption |
| Fuel Rod Processor | 6 | 4 | 4 | 4 kW consumption |
| Nuclear Power Plant | 40 | 20 | 16 | 100 kW generation |

Cooling loss or critical damage shuts the reactor down and pauses fuel use.
Low condition halves power and fuel use. Disabling it also stops cooling
demand; a fueled plant awaiting water retains its demand so supply can recover.
Keep backup power and water storage available to run extractors during an
outage. Select the reactor to inspect its status, active fuel and reserve.

Active fuel, the reserve crate, mining progress and fabrication progress all
survive saves. Recycling returns an intact reserve, but discards the partly
used active rod. Colonists can haul uranium and fuel rods; only mining
requires Driller bots.
See [the nuclear feature guide](features/NuclearPower.md) for details.

## Save compatibility

Saves containing custom buildings, uranium, nuclear fuel rods, reinforced
semiconductors, rocket parts, fuel, owned ships, or any custom patent require
the mod. Use a save from before acquiring this content for
vanilla play; uninstalling does not convert saves. Datacenter-only saves can
still be prepared by recycling the Datacenters and saving to a new slot.

## Windows installation details

If the installer can't find Planetbase, launch the game once through Steam,
close it and retry. If it still can't find the game, or finds multiple copies,
pass the folder containing `Planetbase.exe`. For example, from Command Prompt
in the extracted project folder:

```bat
install.cmd "D:\SteamLibrary\steamapps\common\Planetbase"
uninstall.cmd "D:\SteamLibrary\steamapps\common\Planetbase"
```

You can also set `PLANETBASE_DIR` to the game folder for either mod. In
PowerShell, use `.\install.cmd` or `.\uninstall.cmd`.

If the installer reports a missing compiler, enable or install **.NET
Framework 4.8**, or set `CSC_PATH` to a compatible `csc.exe`. The scripts use
Windows PowerShell 5.1.

## Linux / Proton installation details

If the installer can't find the Proton setup, select **Proton 11.0** in Steam,
launch Planetbase once and close it. Steam libraries on other drives are
usually detected automatically. To select an exact game folder:

```bash
PLANETBASE_DIR="/path/to/Planetbase" bash install.sh
```

The installer leaves Steam launch options unchanged. Uninstalling doesn't
remove saves, settings or unrelated mods.

## Updating a Git clone

For a ZIP download, [follow the player update steps](../README.md#update-or-uninstall) instead.

With Planetbase closed and your Git working tree clean, run **`bash update.sh`**
on Linux or **`update.cmd`** on Windows. This pulls and installs the latest
Tweaks from your branch. If installation fails, fix the reported error and
rerun the updater. To install local edits without pulling, use the regular
installer instead.

## Development

Code lives in `src/PlanetbaseTweaks/`, grouped under `Features/` for each
addition. The root commands delegate to implementations in `scripts/`.
`./build.sh` compiles all runtime C# sources into `build/PlanetbaseTweaks.dll`.
On Windows, `build.cmd` does the same using the .NET Framework compiler;
run `install.cmd` first to provide the loader assemblies. It accepts the same
game-folder argument as the installer.

See [the folder structure](STRUCTURE.md) and
[the agent guide](../AGENTS.md) before adding features. Test code belongs in
`tests/`, and local game disassembly lives under `reference/il/`.
Run `python3 -m unittest discover -s tests -v` for isolated script checks.
The Windows fixture checks run when `pwsh` is available, or can be run directly
with `powershell.exe -NoProfile -ExecutionPolicy Bypass -File tests\windows_scripts.Tests.ps1`
on Windows. See [the test guide](../tests/README.md) for their scope.
