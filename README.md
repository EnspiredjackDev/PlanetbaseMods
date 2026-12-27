# Planetbase Mods

**Planetbase Tweaks** gives an established colony new projects: launch your own trading fleet, run a nuclear plant or host the Colony Olympics. **[Planetbase VR](vr/README.md)** lets you fly over your base and build with motion controllers. Install either mod or both.

> **AI disclosure:** AI tools helped write the code and documentation for both mods. The images below are from the game.

[Download ZIP](https://github.com/EnspiredjackDev/PlanetbaseMods/archive/refs/heads/main.zip) · [Install Tweaks](#install-planetbase-tweaks) · [Install VR](vr/README.md#install-and-launch) · [Player guide](docs/GUIDE.md)

![A Datacenter server rack, a colonist on the climbing wall and a nuclear power plant](docs/images/colony.jpg)

## Install Planetbase Tweaks

These mods are for the **Steam version of Planetbase**. Both Tweaks and VR have been tested on **Windows** and **Linux/Proton**. Planetbase version 1.4.2.

> [!IMPORTANT]
> **Keep a separate save from before installing Tweaks.** You can try an existing colony, but save your modded game in a new slot. Once it contains new buildings, items, patents or ships, it needs Tweaks to load. Uninstalling won't convert it back.

1. Install Planetbase in Steam, launch it once and **close the game**. On Linux, select **Proton 11.0** under **Properties → Compatibility** before that first launch.
2. [Download the ZIP](https://github.com/EnspiredjackDev/PlanetbaseMods/archive/refs/heads/main.zip) and **extract the entire folder** somewhere you can keep it. Don't copy it into the game folder.
3. Open **PlanetbaseMods-main**. For Tweaks, stay in the folder containing this README, **not** the `vr` folder. Choose your system below.

### Windows

Double-click **`install.cmd`** (shown as **install** with type *Windows Command Script* if extensions are hidden). Wait for the installation message before closing the window.

### Linux / Proton

Double click on **`install.sh`** or open a terminal and run:  

```bash
bash install.sh
```

The installer needs `curl` and `unzip`. On either system, it finds the game through Steam, downloads and verifies the BepInEx mod loader if needed, then builds and installs Tweaks. You'll need internet access.  

### Check it worked

Start Planetbase normally through Steam. Use **Settings → Planetbase Tweaks** on the main menu to [choose gameplay features](docs/GUIDE.md#choosing-features). All nine are on by default.

## Tweaks features

| Feature | Description |
| --- | --- |
| [Twin Airlock](docs/GUIDE.md#twin-airlock) | Two independent chambers allow colonists to enter and exit at the same time. |
| [Oxygen upgrades](docs/GUIDE.md#oxygen-upgrades) | Generator upgrades unlock at 100 colonists. An upgraded large generator supports up to 100 people. |
| [Fitness and Colony Games](docs/GUIDE.md#fitness-and-colony-games) | Multi-Domes support gym equipment and a Sports Terminal for the Colony Olympics. Training improves walking and work speed. |
| [Datacenter](docs/GUIDE.md#datacenter) | Each powered Server Rack generates 18–22 coins per full day. Datacenters require a Factory. |
| [Reinforced robots](docs/GUIDE.md#reinforced-robots) | The Reinforced Robotics patent unlocks bots that wear out half as fast as standard models. |
| [Trading fleet](docs/GUIDE.md#trading-fleet) | The Orbital Shipbuilding and Solid Propellant patents unlock trade missions with configurable cargo, selling commission and return goods. |
| [Nuclear power](docs/GUIDE.md#nuclear-power) | The Nuclear Fission patent unlocks plants that use uranium and cooling water to generate 100 kW each. |
| [Telescope warnings](docs/GUIDE.md#telescope-warnings) | Hazard warnings include a countdown once the telescope detects a hazard. |
| [Dynamic Intruder Raids](docs/GUIDE.md#dynamic-intruder-raids) | Established colonies can face up to 25 intruders across two landing sites. A warning from a staffed Security Console sends armed guards running to cover the airlocks. |

[Other controls](docs/GUIDE.md#everyday-controls-and-performance) include **Esc** to skip the initial landing, in-game access to settings and adjustable **Shadow Distance** on **Ultra**.

![A crowd of disguised intruders leaving a passenger ship on a desert landing site](docs/images/intruder-raids.jpg)

*Only one landing site was free. All 20 intruders came on the same ship.*

## Planetbase VR · experimental

![Desktop preview of the VR wrist controls above a colony](docs/images/vr-wrist.jpg)

Fly down to ground level. Raise your left hand to see your colony controls and aim with your right hand to place buildings. VR has its **own installer and launcher**, needs SteamVR and doesn't add anything to saves.

![VR desktop preview at table height with three colonists eating in a canteen](docs/images/vr-canteen.jpg)

**[Set up VR and see the controls →](vr/README.md)**

## Update or uninstall

Close Planetbase first. Use the scripts for the mod you want to update or remove.

- **Update from a ZIP:** Download the latest ZIP above, extract it to a fresh folder and run the installer again. No need to uninstall first. The `update` scripts are [for Git users](docs/GUIDE.md#updating-a-git-clone).
- **Remove Tweaks:** Double-click **`uninstall.cmd`** on Windows or **`uninstall.sh`** on Linux from the extracted folder. Use your pre-mod save to play without Tweaks. [Save compatibility details](docs/GUIDE.md#save-compatibility).
- **Remove VR:** Follow the [separate VR instructions](vr/README.md#install-and-launch).

## Need help?

- **Game not found?** Launch it once through Steam and close it. For multiple Steam libraries or a missing Windows compiler, see [Windows setup](docs/GUIDE.md#windows-installation-details) or [Linux setup](docs/GUIDE.md#linux--proton-installation-details).
- **Installer reports an unrecognized mod or loader?** Don't delete your other mods. Keep the error message and check which version of BepInEx is installed.
- **Still stuck?** [Open an issue](https://github.com/EnspiredjackDev/PlanetbaseMods/issues/new) with the mod, operating system, game version, steps and exact error. For startup problems, include relevant lines from `BepInEx/LogOutput.log` under **Steam → Planetbase → Manage → Browse local files**. Remove personal paths first.

[Project layout](docs/STRUCTURE.md) · [Building and testing](docs/GUIDE.md#development)
