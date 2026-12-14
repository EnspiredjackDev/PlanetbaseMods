# Planetbase Mods

**Planetbase Tweaks** gives an established colony new projects: launch your own trading fleet, run a nuclear plant or host the Colony Olympics. **[Planetbase VR](vr/README.md)** lets you fly over your base and build with motion controllers. Install either mod or both.

The main menu shows each loaded mod's name and version directly above the game version in the bottom-right corner.

> **AI disclosure:** AI tools helped write the code and documentation for both mods. The images below are from the game.

[Download ZIP](https://github.com/EnspiredjackDev/PlanetbaseMods/archive/refs/heads/main.zip) · [Install Tweaks](#install-planetbase-tweaks) · [Install VR](vr/README.md#install-and-launch) · [Player guide](docs/GUIDE.md)

![A Datacenter server rack, a colonist on the climbing wall and a nuclear power plant](docs/images/colony.jpg)

## Install Planetbase Tweaks

These unofficial mods are for the **Steam version of Planetbase**. Both Tweaks and VR have been tested on **Windows** and **Linux/Proton**. The Linux tests used Planetbase 1.4.2 and Proton 11.0.

> [!IMPORTANT]
> **Keep a separate save from before installing Tweaks.** You can try an existing colony, but save your modded game in a new slot. Once it contains new buildings, items, patents or ships, it needs Tweaks to load. Uninstalling won't convert it back.

1. Install Planetbase in Steam, launch it once and **close the game**. On Linux, select **Proton 11.0** under **Properties → Compatibility** before that first launch.
2. [Download the ZIP](https://github.com/EnspiredjackDev/PlanetbaseMods/archive/refs/heads/main.zip) and **extract the entire folder** somewhere you can keep it. Don't copy it into the game folder.
3. Open **PlanetbaseMods-main**. For Tweaks, stay in the folder containing this README, **not** the `vr` folder. Choose your system below.

### Windows

Double-click **`install.cmd`** (shown as **install** with type *Windows Command Script* if extensions are hidden). Wait for the installation message before closing the window.

### Linux / Proton

Right-click inside the extracted folder, choose **Open in Terminal** and run:

```bash
bash install.sh
```

The installer needs `curl` and `unzip`. On either system, it finds the game through Steam, downloads and verifies the BepInEx mod loader if needed, then builds and installs Tweaks. You'll need internet access, but **no Git or code editor**.

### Check it worked

Start Planetbase normally through Steam. Use **Settings → Planetbase Tweaks** on the main menu to [choose gameplay features](docs/GUIDE.md#choosing-features). All eight are on by default.

In a colony, open **Help → Planetbase Tweaks**. Try **Build Interior → Twin Airlock** for a new building that needs no patent. The **?** button on custom buildings opens the relevant help topic.

## What can I do with Tweaks?

| Goal | Where to start |
| --- | --- |
| [Shorten airlock queues](docs/GUIDE.md#twin-airlock) | Build a Twin Airlock for two independent chambers. People can even pass in opposite directions. |
| [Get more oxygen](docs/GUIDE.md#oxygen-upgrades) | At 100 colonists, select a generator and click **O₂**. A large one can support up to 100 people. |
| [Host the Colony Olympics](docs/GUIDE.md#fitness-and-colony-games) | Add gym equipment and a Sports Terminal to a Multi-Dome. Training improves walking and work speed. |
| [Earn trade coins](docs/GUIDE.md#datacenter) | Build a Factory, then a Datacenter. Each powered Server Rack earns 18–22 in-game coins per full day. |
| [Build longer-lasting bots](docs/GUIDE.md#reinforced-robots) | Buy Reinforced Robotics from a trader. Reinforced bots wear out half as fast. |
| [Send ships to trade](docs/GUIDE.md#trading-fleet) | Buy Orbital Shipbuilding and Solid Propellant, then choose your cargo, commission and return goods. |
| [Keep the lights on overnight](docs/GUIDE.md#nuclear-power) | Buy Nuclear Fission, put Driller bots to work mining uranium and supply cooling water for 100 kW per plant. |

You can also **press Esc to skip the landing**, change settings without leaving a colony and see [countdowns for detected hazards](docs/GUIDE.md#telescope-warnings). On **Ultra**, adjust [Shadow Distance](docs/GUIDE.md#everyday-controls-and-performance) in Settings to balance detail and performance.

## Planetbase VR · experimental

![Desktop preview of the VR wrist controls above a colony](docs/images/vr-wrist.jpg)

Fly down to ground level, raise your left hand to see your colony controls and aim with your right hand to place buildings. VR has its **own installer and launcher**, needs SteamVR and doesn't add anything to saves.

![VR desktop preview at table height with three colonists eating in a canteen](docs/images/vr-canteen.jpg)

**[Set up VR and see the controls →](vr/README.md)**

## Update or uninstall

Close Planetbase first. Use the scripts for the mod you want to update or remove.

- **Update from a ZIP:** Download the latest ZIP above, extract it to a fresh folder and run the installer again. No need to uninstall first. The `update` scripts are [for Git users](docs/GUIDE.md#updating-a-git-clone).
- **Remove Tweaks:** Double-click **`uninstall.cmd`** on Windows or run `bash uninstall.sh` on Linux from the extracted folder. Use your pre-mod save to play without Tweaks. [Save compatibility details](docs/GUIDE.md#save-compatibility).
- **Remove VR:** Follow the [separate VR instructions](vr/README.md#update-or-uninstall).

## Need help?

- **Game not found?** Launch it once through Steam and close it. For multiple Steam libraries or a missing Windows compiler, see [Windows setup](docs/GUIDE.md#windows-installation-details) or [Linux setup](docs/GUIDE.md#linux--proton-installation-details).
- **Installer reports an unrecognized mod or loader?** Don't delete your other mods. Keep the error message and check which version of BepInEx is installed.
- **Still stuck?** [Open an issue](https://github.com/EnspiredjackDev/PlanetbaseMods/issues/new) with the mod, operating system, game version, steps and exact error. For startup problems, include relevant lines from `BepInEx/LogOutput.log` under **Steam → Planetbase → Manage → Browse local files**. Remove personal paths first.

[Project layout](docs/STRUCTURE.md) · [Building and testing](docs/GUIDE.md#development)
