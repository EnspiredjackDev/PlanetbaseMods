# Planetbase Tweaks player guide

[Install Tweaks](../README.md#install-planetbase-tweaks) · [Save compatibility](#save-compatibility) · [Planetbase VR](../vr/README.md)

| Colony | Production |
| --- | --- |
| [Twin Airlock](#twin-airlock) | [Datacenter](#datacenter) |
| [Oxygen upgrades](#oxygen-upgrades) | [Reinforced robots](#reinforced-robots) |
| [Fitness and Colony Games](#fitness-and-colony-games) | [Trading fleet](#trading-fleet) |
| [Telescope warnings](#telescope-warnings) | [Nuclear power](#nuclear-power) |
| [Dynamic Intruder Raids](#dynamic-intruder-raids) | |

## Choosing features

**Main menu → Settings → Planetbase Tweaks** toggles each feature for all colonies. All nine start enabled. Changes take effect when you start or load a save.

**Keep a separate save before disabling features.** Custom buildings and equipment stop working, and upgraded generators and reinforced bots lose their bonuses. If a save needs a disabled feature, choose **Cancel** at the warning to re-enable it before loading.

## Everyday controls and performance

| Control | Action |
| --- | --- |
| **Esc** during landing | Skip the opening sequence. |
| **Esc → Settings** | Change graphics, sound, language or controls while paused. |
| **Settings → Shadow Distance** (Ultra only) | Drag left for better performance or right to **Original** for the game's usual shadows. |
| **Help → Planetbase Tweaks** or **?** | Open the in-game guide or help for the selected feature. |

## Twin Airlock

**Build Interior → Twin Airlock** · 3 metal + 3 bioplastic · No patent

<img src="images/twin-airlock.jpg" width="400" alt="Twin Airlock with one colonist inside the glass enclosure and another outside">

Two people can pass at once, even in opposite directions. Power use and cycle time match a regular Airlock.

## Oxygen upgrades

**At 100 colonists:** select a finished generator → **O₂ → Upgrade**.

<img src="images/oxygen.jpg" width="440" alt="Level 1 oxygen upgrade with all materials delivered, waiting for a builder">

The generator keeps running while supplies arrive and an Engineer or Constructor bot installs the upgrade. Reopen **O₂** to check progress or cancel.

<details>
<summary>Capacity and costs by level</summary>

Each step costs **metal / bioplastic / semiconductors**. Allow **1 kW and 1 water unit per 20 people** of capacity.

| Level | Small capacity | Small cost | Large capacity | Large cost |
| --- | ---: | ---: | ---: | ---: |
| Original | 20 people | — | 30 people | — |
| 1 | 30 | 3 / 2 / 1 | 45 | 5 / 3 / 2 |
| 2 | 40 | 6 / 4 / 2 | 60 | 10 / 6 / 4 |
| 3 | 50 | 12 / 8 / 4 | 80 | 20 / 12 / 8 |
| 4 | 60 | 24 / 16 / 8 | 100 | 40 / 24 / 16 |

</details>

## Fitness and Colony Games

**Multi-Dome → Edit** adds gym equipment. Select a colonist → **treadmill icon** to check fitness and skills. Training improves walking and work speed by up to **15%**.

<img src="images/sports.jpg" width="440" alt="Sports Terminal showing Auto-schedule and the equipment required for each competition">

- **Single sport:** place a Sports Terminal and two treadmills, two weight benches or two climbing walls in the same dome.
- **Colony Olympics:** place the terminal and one of each in a large dome.
- **Schedule:** meets start automatically at dawn with two days between events. Use **Sports Terminal → trophy** to start one manually or turn off **Auto-schedule**.

<details>
<summary>Gym equipment, costs and rewards</summary>

Only the mat and bag fit a small dome among the new items. The Gravity Training Chamber requires **Advanced Sports Science** (750 coins plus commission).

| Equipment | Metal | Bioplastic | Chips | kW | Training |
| --- | ---: | ---: | ---: | ---: | --- |
| Yoga Mat | 0 | 1 | 0 | 0 | Endurance and morale |
| Punching Bag | 1 | 1 | 0 | 0 | Strength and morale |
| Weight Bench | 2 | 1 | 0 | 0 | Strength |
| Exercise Bike | 1 | 2 | 0 | 0 | Cardio and endurance |
| Climbing Wall | 3 | 2 | 1 | 1 | All three skills |
| Sports Terminal | 1 | 1 | 1 | 1 | Competitions and results |
| Gravity Training Chamber | 4 | 3 | 2 | 5 | Double gains in all skills |

Fitness and skills drop by 5 points per day. Colonists qualify with 15 seconds on event equipment during a meet. With at least two entrants, the winner earns a title and the colony gains 10 percentage points of morale.

</details>

## Telescope warnings

When a telescope detects a sandstorm, blizzard or solar flare, a countdown appears below the colony stats. It turns red in the last **30 seconds**.

<img src="images/telescope.jpg" width="400" alt="A sandstorm due in 25 seconds and a solar flare possible in 2 minutes 15 seconds">

**Earliest** means a solar flare may wait until morning or until another hazard ends.

## Dynamic Intruder Raids

**The first two attacks stay at normal strength**, including when you first load an older colony. Planetbase still decides when intruders arrive. The same landing permissions and challenge rules apply.

<img src="images/intruder-raids.jpg" width="560" alt="Disguised intruders disembark from a passenger ship on a desert planet">

Keep a **Security Console** staffed. Its operator has a 50% chance of spotting a suspicious transmission from a raid of 15–18 and always warns you about groups of 19 or more.

On a warning, available armed guards **run to the rooms just inside the likely airlocks**. They split up to cover separate approaches and can move if the passengers head for a different entrance. The operator stays at the console. You keep control of the alert level.

The passengers are still in disguise. Guards wait for identification before opening fire. Once the passengers are inside, the guards return to their usual duties or join the fight.

<details>
<summary>Raid sizes and recovery</summary>

Up to six guards cover each room, with at most 16 on watch across the colony. Guards use the same running speed as in pursuit and stay on watch for up to 90 seconds of game time. Local threats take priority. Red Alert lets both teams respond to identified intruders further away.

The colony must meet both thresholds in a row. Larger raids also need **three armed guards per intruder**. Having too few guards for a larger raid leaves ordinary attacks unchanged.

| Colonists | Prestige | Maximum intruders | Armed guards for that maximum |
| ---: | ---: | ---: | ---: |
| 100 | 450 | 12 | 36 |
| 175 | 600 | 15 | 45 |
| 250 | 750 | 18 | 54 |
| 300 | 850 | 20 | 60 |
| 400 | 950 | 25 | 75 |

After two successful defences, the limit starts at 12 and rises by two per successful defence up to the colony's maximum. When all sizes are available, 55% of attacks use the game's usual numbers, 30% bring 11–14 intruders, 12% bring 15–18 and 3% bring 19–25. If a group is too large, the game picks from the highest eligible range below it. A group of 19 or more splits between two free landing sites when possible. The maximum applies to both ships combined.

- A raid of 15 or more gives you one ordinary attack to recover.
- Losing at least three colonists and at least 2% of the population during a fight drops your progress by two defences and gives you two ordinary attacks.
- Sandstorms, blizzards and solar flares prevent larger raids while active and for one colony day afterward.

The colony remembers its defences, recovery, inbound ships and any time left on watch across saves. Turning the feature off restores normal raid sizes and stops the early response. Intruders already on the ground stay in play.

</details>

## Datacenter

**Build a Factory → Build Interior → Datacenter → Edit → Server Rack**

<img src="images/server-rack.jpg" width="320" alt="A Server Rack inside a Datacenter">

Each Datacenter holds **four racks**. Each rack earns **18–22 coins per full day of powered operation**. The colony receives one combined payment at day's end.

<details>
<summary>Building costs and power</summary>

| Item | Metal | Bioplastic | Semiconductors | Power draw |
| --- | ---: | ---: | ---: | ---: |
| Datacenter | 12 | 10 | 4 | 3 kW |
| Server Rack | 4 | 2 | 5 | 8 kW |

A Datacenter with all four racks active draws **35 kW**.

</details>

## Reinforced robots

**Reinforced Robotics** · 800 coins plus trader commission

<img src="images/robots.jpg" width="440" alt="Reinforced bots with striped guards behind standard bots of the same three types">

Reinforced bots wear out half as fast and take half damage from storms and solar flares.

1. **Factory → Edit → Reinforcement Foundry:** combine 1 metal and 1 semiconductor to make a reinforced semiconductor.
2. **Robotics Facility → Edit → Reinforced Bot Workshop:** choose a Carrier, Constructor or Driller. Constructors and Drillers still need their usual patents.

<details>
<summary>Workshop and robot costs</summary>

| Machine | Metal | Bioplastic | Semiconductors | Power draw |
| --- | ---: | ---: | ---: | ---: |
| Reinforcement Foundry | 2 | 1 | 1 | 1 kW |
| Reinforced Bot Workshop | 4 | 2 | 2 | 4 kW |

Each bot needs **1 reinforced semiconductor** plus 1 metal, 1 bioplastic and 1 standard semiconductor.

</details>

## Trading fleet

**Orbital Shipbuilding** (1,600 coins) + **Solid Propellant** (1,200 coins), plus trader commission

<img src="images/trading-port.jpg" width="400" alt="A trading ship docked at a Trading Port">

1. **Factory → Edit:** add a Rocket Parts Workshop and Solid Fuel Press.
2. Build a **Starport**, then **Build Exterior → Trading Port → Manage fleet → Shipbuilding**.
3. Select a ship, choose up to **30 cargo units**, **1–6 fuel** (one trading day each) and preferred returns. Higher commission earns more per sale but makes sales less likely.
4. Choose **Dispatch** to start loading. On return, coins arrive automatically. Use **Manifest / unload → Unload all** or leave goods aboard for the next sale.

<details>
<summary>Fleet costs, recipes and return trips</summary>

| Building | Metal | Bioplastic | Semiconductors | Power draw |
| --- | ---: | ---: | ---: | ---: |
| Trading Port | 30 | 20 | 12 | 8 kW |
| Rocket Parts Workshop | 6 | 4 | 3 | 3 kW |
| Solid Fuel Press | 4 | 4 | 2 | 2 kW |

- **Rocket part:** 2 metal + 1 semiconductor + 1 bioplastic.
- **Fuel:** 1 metal + 1 bioplastic + 1 medicinal plant.
- **Ship:** 12 rocket parts + 10 metal + 6 bioplastic + 8 semiconductors, then two powered days of assembly.

Imports cost 15% above normal value, paid from sales. Unsold cargo returns home. Ships wait in orbit if no operational Trading Port is free.

</details>

## Nuclear power

**Nuclear Fission** · 500 coins plus trader commission · **100 kW** per healthy plant

<img src="images/nuclear-plant.jpg" width="400" alt="Nuclear Power Plant with a yellow radiation symbol on the roof">

1. **After a Robotics Facility:** place a Uranium Mine on a mountain. Only **Driller bots** can mine uranium.
2. **Processing Plant → Edit → Fuel Rod Processor:** an Engineer turns 1 uranium and 1 metal into a rod.
3. **After a Factory:** build a Nuclear Power Plant outside and supply **10 water units** for cooling. One rod lasts **three days** at full power.

**Keep backup power for water extractors.** The plant shuts down without cooling.

<details>
<summary>Building costs and maintenance</summary>

| Building | Metal | Bioplastic | Semiconductors | Power |
| --- | ---: | ---: | ---: | ---: |
| Uranium Mine | 16 | 6 | 6 | 6 kW used |
| Fuel Rod Processor | 6 | 4 | 4 | 4 kW used |
| Nuclear Power Plant | 40 | 20 | 16 | 100 kW generated |

Keep spares for repairs. Low condition halves output; critical damage stops the plant. Select the plant to check active fuel and the reserve rod. [More on nuclear power](features/NuclearPower.md).

</details>

## Save compatibility

**Keep a pre-mod save for vanilla play.** Saves with custom buildings, equipment, resources, ships or patents require Tweaks. Disabling features or uninstalling does not convert them.

E.g. If Datacenters are your only custom content, recycle them and save to a new slot before uninstalling.

## Windows installation details

If setup can't find Planetbase, launch it once through Steam, close it and retry. To select a specific copy, run the appropriate command from the extracted folder:

```bat
install.cmd "D:\SteamLibrary\steamapps\common\Planetbase"
uninstall.cmd "D:\SteamLibrary\steamapps\common\Planetbase"
```

In PowerShell, prefix each command with `.\`. You can also set `PLANETBASE_DIR`. For a missing compiler, install **.NET Framework 4.8** or set `CSC_PATH` to a compatible `csc.exe`.

## Linux / Proton installation details

If setup can't find Proton, select **Proton 11.0** in Steam, launch Planetbase once and close it. To specify the game folder:

```bash
PLANETBASE_DIR="/path/to/Planetbase" bash install.sh
```

## Updating a Git clone

Close Planetbase and start with a clean working tree. Run `update.sh` on Linux or `update.cmd` on Windows to pull and install from your branch. For local edits, use the installer instead. [ZIP update instructions](../README.md#update-or-uninstall).

## Development

Build with `build.sh` or `build.cmd`. On Windows, run `install.cmd` first for loader assemblies. Run script checks with `python3 -m unittest discover -s tests -v`.

[Project layout](STRUCTURE.md) · [Contributor guide](../AGENTS.md) · [Testing](../tests/README.md)
