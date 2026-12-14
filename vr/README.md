# Planetbase VR

Explore your colony at ground level or fly above the domes. Raise your left hand to check resources, then point with your right controller to build.

> **AI disclosure:** AI tools helped write this mod and its documentation. Both images are in-game captures from the VR desktop preview.

[Download ZIP](https://github.com/EnspiredjackDev/PlanetbaseMods/archive/refs/heads/main.zip) · [Install and launch](#install-and-launch) · [Controls](#controls) · [Back to Planetbase Tweaks](../README.md)

![Three colonists sharing a meal in a canteen, with the colony visible through the windows](../docs/images/vr-canteen.jpg)

**Experimental and standalone.** You can use VR with or without Tweaks. It adds no permanent content to saves. Planetbase VR has been tested on native Windows and Linux/Proton. Menu grabbing and building-size controls still need dedicated headset checks.

## Install and launch

You'll need **Planetbase on Steam**, **SteamVR**, a headset with tracked controllers, [Python 3.9 or newer](https://www.python.org/downloads/) and internet access. Bindings are included for Steam Frame, Index and Oculus Touch.

1. Launch Planetbase once in Steam, then **close the game**. On Linux, first select **Proton 11.0** in the game's **Properties → Compatibility**. Install **Steam Linux Runtime 3.0 (sniper)** from Steam's Tools library if missing.
2. [Download the whole project](https://github.com/EnspiredjackDev/PlanetbaseMods/archive/refs/heads/main.zip) and **extract it**. Keep the folder for launching VR. If you already downloaded Tweaks, use the same folder.
3. Follow the instructions for your system. The installer downloads and checks the required Valve files and installs the shared BepInEx loader if needed.

### Windows

1. Open **PlanetbaseMods-main → vr**. Double-click **`install.cmd`** there, not the one in the parent folder. Wait for it to finish.
2. Connect the headset, start SteamVR and double-click **`launch.cmd`** in that same `vr` folder.
3. At the Planetbase title screen, focus the game window and press **F8** to enter VR.

The mod stays installed until you uninstall it. For each VR session, start SteamVR, launch Planetbase and press **F8**. To enter VR automatically at the title screen, set `StartEnabled = true` under `[VR]` in `BepInEx/config/local.planetbase.vr.cfg`.

### Linux / Proton

In **PlanetbaseMods-main** (the folder **containing** `vr`), right-click and choose **Open in Terminal**. Install once:

```bash
bash vr/install.sh
```

For each session, start Steam and SteamVR, connect your headset, then run:

```bash
bash vr/launch.sh
```

VR should activate at the title screen. Use this launcher for headset play, not Steam's regular **Play** button. Your desktop launch options stay unchanged.

### First flight

Keep the game window focused so menus receive clicks. VR flight starts from the game's regular camera position after loading or landing. Use the **right stick** to fly. Raise your **left hand** to chest height and look at it. Point the right laser at a button and squeeze the **right trigger**. Press **right A** for a larger panel or **F10** if a menu is out of reach. **F8** returns to desktop play.

## Update or uninstall

Close Planetbase first. To update, extract a fresh ZIP and repeat the VR installation. To remove only VR, double-click **`vr\uninstall.cmd`** on Windows or run `bash vr/uninstall.sh` from the project folder on Linux. Saves, VR settings and Tweaks are preserved.

<details>
<summary>Launch troubleshooting and logs</summary>

If Windows can't find Python, check that `py -3 --version` or `python --version` shows 3.9 or newer in Command Prompt. Windows also needs PowerShell 5.1 and the .NET Framework 4 compiler. See [Windows Steam discovery and compiler help](../docs/GUIDE.md#windows-installation-details).

**Linux:** If the headset shows no image or reports `InvalidTexture`, close
the game and use `bash vr/launch.sh` instead of Steam's **Play** button.
For startup errors, check `build/vr/launch.log` in the extracted project
folder. If the launcher can't find Planetbase, pass
`--game "/path/to/Planetbase"` after the launch command.

[Report a problem](https://github.com/EnspiredjackDev/PlanetbaseMods/issues/new) with your OS, headset, controllers, launch method and exact error. Remove personal paths from log excerpts.

</details>

## Controls

You can edit bindings in SteamVR.

| Control | Action |
| --- | --- |
| Right stick | Fly forward/backward and sideways relative to the right controller by default |
| Left stick, laser away from UI | Up/down; left/right gives 30-degree snap turns |
| Left stick, laser on UI / dialog open | Scroll the native interface |
| Left stick up/down, placing a building | Select a larger/smaller building size |
| Right trigger on the MOVE MENU bar | Hold to move the floating menu |
| Left stick up/down, holding MOVE MENU | Push the menu away / pull it closer |
| Right trigger | Laser left-click, including hold/drag |
| Right grip | Right-click / cancel (Index: right B) |
| Right A | Open/close a larger fallback UI panel; restore hidden HUD |
| Left trigger | Toggle Comfort Mask |
| Left grip | Recenter the interface (Index: left B) |
| Right B | Escape / menu (Index: left A) |
| Left stick click | Space |
| Right stick click | Show/hide experimental keyboard |
| F8 | Enter/leave VR |
| F9 | Toggle Comfort Mask |
| F10 | Recenter the interface |
| F11 | Switch flight direction between head and right controller |

## Wrist controls and building

![VR wrist menu showing the oxygen generator cost and build toolbar against the Martian landscape](../docs/images/vr-wrist.jpg)

Status, resources, build buttons and notifications appear above your left
hand. Dialogs and the title screen use a larger floating menu. The colony
loading screen stays in front of you, even with the HUD hidden. When the
large continue prompt appears, squeeze the **right trigger**; no aiming
is needed. A mouse click or key still works. Press
**right A** to open that menu if you can't reach an interface on the wrist,
including one added by another mod.

**Place a building:** choose it on the wrist, aim the right laser at valid
ground, then press and release the right trigger. Placement occurs on
release. Right grip cancels (Index: right B).

**Change building size:** while a module preview is active, push the **left
stick up for larger, down for smaller** or use **− / Size / +** on the wrist.
The left stick changes size instead of altitude while placing.

**Move a menu closer:** aim at the **MOVE MENU** bar above a floating menu,
hold **right trigger**, then move/point the right controller to reposition it.
While holding, **left stick down pulls it closer; up pushes it farther away**.
Release to leave it there for the session. **F10** or **Recenter** restores
its default position.

**Connect buildings:** select two compatible modules with the right laser,
raise the wrist, and click **Connect buildings** below the wrist controls.

The dock hides when your left hand is lowered or behind your view. Raise it
near chest height and look toward it to bring it back. In VR settings, you
can resize the wrist HUD from **0.10 m to 1.20 m** (default **0.25 m**) or turn
off **Hide HUD when wrist is lowered**.

Native text input, every menu dialog and individual controller bindings
still need headset testing.

## Comfort and flight settings

The **Comfort Mask** narrows your field of view while you move. It's off by
default; toggle it with **F9**, **left trigger** or **Comfort Mask: ON/OFF** on
the wrist.

Flight gets faster as you climb. Adjust speed in VR settings. You steer
with the right controller by default; press **F11** or change
**Flight direction** to steer with your head instead. Updates keep your saved
VR preferences; you can change them in **VR settings**.

<details>
<summary>Developer notes and testing limits</summary>

Run `bash vr/build.sh` or `vr\build.cmd` to build `build/vr/PlanetbaseVR.dll`
without rebuilding Tweaks. See the [VR runtime test guide](../tests/VR/README.md)
for diagnostics and known testing limits.

</details>
