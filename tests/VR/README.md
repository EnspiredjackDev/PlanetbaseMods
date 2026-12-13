# VR diagnostic

Read [the shared protected-data runbook](../../docs/TESTING.md) first.
Compile without installing:

```bash
python3 tests/VR/build_runtime.py
```

With the game closed, back up the player Saves/Settings/Profile directories.
Install only `build/tests/VrRuntimeChecks.dll` as a temporary plugin, beside
the separately installed `PlanetbaseVR` plugin. Add `VrRuntimeChecks.path`
beside that diagnostic DLL with an absolute Windows path to an existing
scratch directory outside player data. It needs no custom save files.

Launch normally through Steam. This diagnostic claims the session at the
title, checks native subsystem discovery, starts a **non-stereo desktop
preview**, captures the native GUI, attempts an actual mouse click on the
VR settings button, stops and checks camera/object cleanup, and probes the
real backend. It then creates a disposable colony, suppresses autosaves and
all player saves, finishes the intro with the existing Esc-skip plugin when
available, and checks camera movement, head transforms, laser routing,
panel protection, GUI capture, comfort geometry and restoration.

The diagnostic writes `assertions.log`, `result.txt`, UI texture captures and
desktop screenshots, then quits its test session. It is intentionally
separate from normal player launch. `PlanetbaseTweaks` is not a plugin
dependency; without its intro skip, the landing must finish normally.

The original checks ran November 29, 2026. They establish desktop rendering
and routing only. A desktop preview is not proof of headset stereo,
successful compositor submission, optical comfort, native controller
bindings, or every UI interaction. Actual headset acceptance is tracked
separately in [the plan](../../docs/PLAN.md).

Version 0.2.0 adds checks for altitude speed scaling and limits, cropped HUD
UV mapping, the absence of a full-screen panel in normal colony play,
left-hand movement and tracking loss, laser intersection with a wrist tile,
and switching to/from a larger panel for native dialogs. The diagnostic
injects a left-hand pose in desktop preview; it does not pretend that pose
is evidence of live controller tracking or in-headset hand ergonomics.

Version 0.2.1 also checks controller-directed forward motion/pitch,
independence from head rotation, selection of head mode, the compact 45 cm
wrist width, and notification placement below the centre controls. A fixture
notification's entry animation is completed directly because the test colony
is paused; the mod leaves real notification timing unchanged.

Afterward remove the diagnostic DLL and path file, compare player data
against backup, preserve evidence, and use a normal launch with only the
playable plugins.

Version 0.3.0 adds actual construction checks: a controller ray starting
250 units above clear terrain creates a valid native preview; a held trigger
does not place it; release runs native `updateUi` and places a real site.
A second native module provides a compatible connection. The diagnostic
checks the wrist connection control, clicks it through native window events,
and verifies a real cable in the module's links. Controller poses and trigger
states are injected into the mod's frame input in this desktop diagnostic;
the native building/collision and connection eligibility code stays active.

It also renders a complete native Oxygen Generator tooltip into the separate
tooltip texture and checks the card's UVs cover the full measured bounds.
Watch checks cover raising, lowering, and a hand behind the head. These are
controlled runtime checks, not an optical assessment of the physical wrist
gesture. The protected colony is never saved.

Version 0.4.0 exercises grabbing a floating menu by its visible handle,
controller movement, pushing/pulling depth, release consumption, retained
position and recentering. Construction checks now grow/shrink the real solar
panel preview through native Zoom input, verify minimum/maximum sizes, and
activate the wrist plus button using window mouse events. The preview must
remain unplaced during that UI click; only the later injected world-trigger
release can place it. The diagnostic checks that the wrist HUD matches the
configured width, including when running with a custom slider setting.

Version 0.4.2 enters a new colony from an active VR preview and checks the
starting position and heading against the native landing-camera placement.
To check loading instead, place a **copy** of a first-planet colony save
named `camera-load.sav` in the scratch directory before launch. This phase
checks the VR start against the native deserialized camera position and yaw.

Version 0.4.3 also holds at the native continue gate to capture the prompt.
It checks that the loading panel follows the view with the HUD hidden,
then uses the mouse-event bridge to click outside the prompt when the
window is focused. The panel must clear without unhiding the HUD.

For script checks use:

```bash
python3 -m unittest discover -s tests -v
```

The VR cases cover independent installation/removal, unknown/modified file
protection, copy rollback, loader sharing, ownership traversal, action
bindings and the isolated DXVK launch environment. They use fixtures and
never install into the real game.
