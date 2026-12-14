# Twin Airlock runtime checks

Read [the protected runtime procedure](../../docs/TESTING.md) first. This is a
separate diagnostic plugin, excluded from the playable build.

1. Close the game and back up the entire player Planetbase directory, with
   hashes. Choose an existing empty scratch directory outside player data.
2. Run `python3 tests/TwinAirlock/build_runtime.py`.
3. Install only `build/tests/AirlockRuntimeChecks.dll` beside the playable
   plugin, plus `AirlockRuntimeChecks.path` containing the absolute Windows
   scratch path (for example `Z:\tmp\airlock-checks`).
4. Write `phase.txt` in scratch and launch normally through Steam. Use a fresh
   game process for each phase.

| Phase | Coverage |
| --- | --- |
| `new` | Disposable colony and native landing; build-menu availability, placement, corridor connection, 3/3 cost, unchanged native airlock cost/power; concurrent same/opposite-direction cycles, queueing, cancellation and blackout; native AI and running simulation with hauling colonists; rendered comparison; save two active chambers and one waiting person to `airlock.sav`. Refuses to overwrite that fixture. |
| `reload` | Load `airlock.sav` in a fresh process, compare saved lane, stage, timer, character ID, position, target and suit/location; finish both cycles and the queue. |
| `old` | Load an untouched existing colony copied to scratch as `old.sav`; verify it loads without adding a Twin Airlock. |
| `art` | Reload the fixture, check each interior door's centre split, neighbouring lane clearance and closing pose, verify both shell meshes stay visible with Show Tops off and on, and capture interior, close/distant and icon/menu views. Sets fixture oxygen/power and neutral construction colour for the material comparison; does not save these presentation changes. |

The harness suppresses autosaves and permits only its explicit scratch save.
Assertions and captures have unique run names. It requests exit when finished.
Remove the diagnostic DLL and path marker afterward, compare/restore protected
player data, verify the playable plugin's installation hash, and check a
regular launch without diagnostics.

The `new` phase also checks the exterior door at exit, halfway through
closing and fully closed after the lane has been released.
Fixture buildings are completed by test calls. Most edge cases invoke native
interaction updates with controlled time steps. The hauling check uses the
native AI entry rule and real simulation updates on a connected solar/water
grid. This is not physical mouse input automation or a long-term colony test.
