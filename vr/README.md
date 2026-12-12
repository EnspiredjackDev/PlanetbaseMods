# Planetbase VR — experimental standalone mod

Separate BepInEx plugin (`local.planetbase.vr`), separate DLL, configuration,
build, installation record and uninstaller. It does not require Planetbase
Tweaks and adds no persistent content to saves. Both mods can share BepInEx.

This is an experimental prototype. The user confirmed working headset VR
with the DXVK/WoW64 launcher in version 0.1.1. The mod now includes a split
left-hand HUD, altitude-scaled flight, movable floating menus and building-size
controls. Version 0.4.0's desktop runtime checks passed; the new grab gesture
and size controls still need in-headset assessment.
See [verification](../docs/PLAN.md).

## Install and launch on Linux / Proton

Requires Python 3.9 or newer, Steam, Planetbase, Proton 11.0, and SteamVR.
Close Planetbase before installation or removal. From the repository:

```bash
./vr/install.sh
./vr/launch.sh
```

These are separate operations. Start SteamVR and connect the headset before
launching. The VR launcher starts a DXVK session through Steam Linux Runtime
3 (sniper), then activates VR at the title screen. An ordinary Steam launch
keeps the existing desktop options. Press F8 to enter/leave VR manually.

**Use the VR launcher for headset play.** The existing desktop option
`PROTON_USE_WINED3D=1` caused the compositor to reject both eye textures with
`InvalidTexture` on the first headset test. F8 in that desktop session now
explains why a VR launch is needed. The launcher overrides WineD3D for its
own child process; it does not rewrite Steam launch options or change Proton.
It also defaults this child to Proton's WoW64 mode, letting the 32-bit game
use the installed 64-bit Vulkan driver. The conventional 32-bit DXVK path
failed before plugin startup on the local system because the matching AMD
Vulkan driver was absent. `PROTON_USE_WOW64=0 ./vr/launch.sh` explicitly
selects conventional mode on systems with working 32-bit drivers.

Steam must already be running. Launch logs are in `build/vr/launch.log`;
runtime errors are in the normal BepInEx and Planetbase player logs.
Discovery and `--game "/path/to/Planetbase"` follow the main project's Steam
discovery. The existing `STEAM_DIR`, `PLANETBASE_DIR`, `PROTON_DIR` and
`COMPAT_DIR` overrides work on Linux.

## Controls

Default action bindings are included for Steam Frame controllers, Index
controllers and Oculus Touch. SteamVR bindings can be edited normally.

| Control | Action |
| --- | --- |
| Right stick | Fly forward/backward and sideways relative to where you look |
| Left stick, laser away from UI | Up/down; left/right gives 30-degree snap turns |
| Left stick, laser on UI / dialog open | Scroll the native interface |
| Left stick up/down, placing a building | Select a larger/smaller building size |
| Right trigger on the MOVE MENU bar | Hold to move the floating menu |
| Left stick up/down, holding MOVE MENU | Push the menu away / pull it closer |
| Right trigger | Laser left-click, including hold/drag |
| Right grip | Right-click / cancel (Index: right B) |
| Right A | Open/close a larger fallback UI panel; restore hidden HUD |
| Left trigger | Toggle movement comfort mask ("cone") |
| Left grip | Recenter the interface (Index: left B) |
| Right B | Escape / menu (Index: left A) |
| Left stick click | Space |
| Right stick click | Show/hide experimental keyboard |
| F8 | Enter/leave VR |
| F9 | Toggle movement comfort mask |
| F10 | Recenter the interface |
| F11 | Switch flight direction between head and right controller |

During colony play, status, resources, action buttons, notifications and
selected-object details appear as separate transparent sections above the
**left controller**. Move your left hand to move the HUD; text stays facing
you as the wrist rolls. Aim the right laser at a section to use its native
controls. Aim away from the hand to select or place objects in the world.
There is no full-screen gray background.

Native dialogs and title screens use the larger floating panel. Opening a
dialog hides wrist duplicates; closing it brings the wrist HUD back.
Right A opens a full-panel fallback for extra UI from other mods or awkward
layouts. Ordinary build/action toolbar controls remain on the hand.
The wrist defaults to **35 cm wide**, with a size slider in
VR settings and a `WristWidth` configuration entry. Notifications now sit
directly below the central controls; warnings sit above status.
Losing left-hand tracking hides the dock;
the larger panel remains available with right A.

The dock samples the original UI texture and maps each hit back to its
original mouse position. A click begun on the wrist remains a UI gesture
through release, preventing accidental world placement behind your hand.

Laser clicks on UI use actual Windows mouse events, preserving the native
GUI's drag and button handling. Desktop focus is required for GUI
mouse/keyboard delivery. World selection, placement and cancellation use
controller button edges directly at the game's input call sites, without
depending on desktop mouse event delivery. Tracking loss cancels a world
press instead of turning it into a placement release.

**Place a building:** choose it on the wrist, aim the right laser at valid
ground, then press and release the right trigger. Placement occurs on
release, following the normal game behavior. Right grip cancels (Index:
right B). VR placement rays extend to 20,000 units instead of the desktop
game's 150-unit module / 100-unit component limits; all normal terrain,
collision, component and resource rules still apply.

**Change building size:** while a module preview is active, push the **left
stick up for larger, down for smaller**. Holding repeats after a short delay.
The wrist also shows **− / Size / +** controls. These use the native sizing
path, so available sizes, patent restrictions, costs and the preview update
normally. Left-stick vertical flight is reserved for size selection during
placement; right-stick flight and normal GUI scrolling remain available.
Buildings with one size stay at that size.

**Move a menu closer:** aim at the **MOVE MENU** bar above a floating menu,
hold **right trigger**, then move/point the right controller to reposition it.
While holding, **left stick down pulls it closer; up pushes it farther away**.
Release to leave it there. Flight and GUI clicks are suppressed throughout
that grab. The chosen pose is retained for the current VR session; **F10** or
**Recenter** restores the default pose. Dialogs and the right-A fallback share
this position, while the wrist HUD still follows the left hand.

**Connect buildings:** select two compatible modules with the right laser,
raise the wrist, and click **Connect buildings** below the wrist controls.
It appears only when the native game considers that pair linkable and calls
the normal connection action. The green link preview still appears in the
world.

Build descriptions and other native hover tooltips now render on their own
card above the wrist. Their full text, icons and costs are captured
separately from the toolbar, so they are not clipped by its crop. The card
does not steal the hovered button's laser hit.

The dock hides when your left hand is lowered or behind your view. Raise it
near chest height and look toward it to bring it back. Visibility uses
different show/hide thresholds to avoid flickering and remains open during a
UI press. Disable **Hide HUD when wrist is lowered** in VR settings, or set
`UI.HideLoweredWrist = false`, to keep the previous always-visible behavior.
Larger dialogs and the right-A fallback remain available independently.

Native text input, every menu dialog and individual controller bindings
still need headset testing.

Comfort narrows the visible peripheral area during joystick movement and
opens it again at rest. It does not change the headset projection or promise
to prevent motion sickness. It is optional and enabled initially.

Use **F9**, **left trigger**, or the wrist's **Cone: ON/OFF** button to toggle
the comfort mask. The settings strip also opens speed/angle settings, the
keyboard, recentering and the wrist/floating-panel view.

Configuration is stored separately in `BepInEx/config/local.planetbase.vr.cfg`.
Initial ground speed is **60 game units per real second**. By default speed
multiplies by `1 + height / 30` above the colony's ground plane: 120 at height
30, 240 at height 90, up to 1,200. `ScaleSpeedWithHeight`,
`HeightForDoubleSpeed` and `MaximumSpeed` configure this behavior. The base
speed slider supports 0.5–300. Existing configured values are preserved by
the plugin; the local prototype's old 24 default was raised to 60 for this
requested update.

**Flight direction** in VR settings, or **F11**, switches between head-relative
and right-controller-relative movement. In controller mode, forward follows
the laser direction, including pitch, while sideways follows the controller's
right axis. Looking around does not steer flight. Head mode remains the default.
The choice persists as `Flight.ControllerDirection`; controller tracking loss
stops right-stick travel until tracking returns. Left-stick vertical flight
and altitude scaling work in both modes.

## Build and remove

```bash
./vr/build.sh
./vr/uninstall.sh
```

Build compiles only `vr/src/` plus the pinned Valve OpenVR binding. It writes
`build/vr/PlanetbaseVR.dll` and does not rebuild Planetbase Tweaks.
Installation downloads checksum-locked Valve native x86 dependencies and
their license files. First installation can install the same pinned x86
BepInEx loader if absent; it refuses unrecognized destination files.

Removal deletes only recorded files whose hashes still match. Modified files
and their ownership records are retained for a later retry. Other plugins,
the shared loader, saves, settings and VR configuration are preserved. The
original gameplay mod's install and uninstall commands remain independent.

Native Windows wrappers are `vr/build.cmd`, `vr/install.cmd`,
`vr/uninstall.cmd` and `vr/launch.cmd`. They require Python 3.9+, Windows
PowerShell 5.1 and .NET Framework 4's compiler. Windows behavior has not been
tested on a Windows machine.

VR uses the same Windows Steam discovery as the main mod. Differently
capitalized paths to the same installation are deduplicated. Discovery
failures include the actual PowerShell error instead of only its exit code.
On an older checkout, setting `PLANETBASE_DIR` in Command Prompt before running
the commands bypasses the duplicate-discovery bug; see the
[Windows troubleshooting note](../README.md#windows-installation).

## Implementation and limits

Valve's native Unity OpenVR XR display/input subsystems render stereo.
Head and controller poses use the same seated tracking origin. Native
camera motion is suspended in active colony VR while intro stages continue.
Head position and rotation are applied to the world and overlay cameras,
with explicit per-eye views. The built-in GUI is captured at the desktop's
resolution, then sampled into cropped wrist sections or a transparent dialog
panel. Native tooltips use a separate render target and complete measured
bounds. Arbitrary mod GUI can use the full-panel fallback; every native
interaction and unusual resolution still needs assessment in the headset.

Pure install tests are in `tests/test_vr_scripts.py`; the separate runtime
diagnostic and its limits are in [tests/VR](../tests/VR/README.md).
No diagnostic DLL belongs in a playable installation.
