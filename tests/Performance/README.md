# Large-colony rendering benchmark

Follow the [testing runbook](../../docs/TESTING.md) for backup, Steam launch
and cleanup. This diagnostic automatically loads a copy, blocks saves and
autosaves, returns to the title and quits. Keep it out of a playable install.

1. With the game closed, copy a large desert colony to `bench.sav` in a fresh
   scratch directory outside player data. Use a wide saved view with powered
   domes near the camera, between 65 and 90 units away, and beyond 100 units.
   The checks expect Ultra quality with point shadows enabled and
   `ShadowDistance = 90`.
2. Run `python3 tests/Performance/build_runtime.py`. Place only
   `build/tests/PerformanceRuntimeChecks.dll` and `PerformanceRuntimeChecks.path`
   in `BepInEx/plugins`. The path file contains the absolute Windows path
   to the scratch directory. Record both hashes for cleanup.
3. Back up `BepInEx/config/local.planetbase.tweaks.cfg`. For the first run,
   set `OptimizeDistantShadows = false` and put `baseline` in `phase.txt`
   in scratch. Launch through Steam. For the second run, enable the option,
   set the phase to `optimized` and launch again using the same save.
   The phase selects assertions only. Check the loader log for the active
   setting and the unique scratch log for `ALL PASS` on each run.
4. Compare the day and night captures and frame timings. Remove both owned
   diagnostic files, restore the original configuration and verify player
   files and a normal launch as described in the runbook.

The harness temporarily uncaps rendering and measures real frame intervals
after warm-up. It sets the time of day, advances the simulation to settle
lighting, and records mean, median and 95th-percentile milliseconds per frame,
average FPS and time inside the game's fixed update. The pan is scripted
with the colony paused. The running samples use normal speed and a separate
4× cutaway. Runs can advance by different amounts of simulation time during
fixed frame counts. Repeat comparisons before drawing conclusions.

The checks also cover the shadow fade, moving close while paused, power loss
and light recreation, the point-shadow quality flag, daytime cleanup, camera
visibility distances and restoring the shared main light on the title screen.
