# Multi-Dome runtime checks

Follow the [player-data protection and cleanup steps](../../docs/TESTING.md)
before testing. Run `python3 tests/Sports/build_runtime.py` to compile the
separate diagnostic. Only while the game is closed, place the resulting
`build/tests/SportsRuntimeChecks.dll` and a `SportsRuntimeChecks.path` file in
`BepInEx/plugins`. The marker contains an absolute Windows path to a fresh
scratch directory outside player data. The diagnostic disables autosave and
allows its own explicit scratch saves. Remove both files after testing.

Write the phase to `phase.txt` in scratch and use a separate Steam process
for each phase. Check `assertions-*.log`, `result-*.txt` and the game log.

1. `new` creates large Multi-Domes in a disposable desert colony. It checks
   patent gating, native placement and menu callbacks, grants controlled
   workout time, checks bonuses, and saves `pending.sav` during the Olympics.
   It then tests broadcasts, voluntary training and simulation progress.
2. `reload` loads `pending.sav`, checks mid-workout state, resolves the meet,
   checks the champion and cooldown and saves `paid.sav`. Use a fresh output
   path for each run by copying only `pending.sav` into new scratch if needed.
3. `paid` verifies that `paid.sav` retains one title and a completed meet.
   It also steps night and dawn to check cooldown, manual opt-out, disabled
   terminals and rotation between eligible sports across XML round trips.
4. `old` uses a copy of a pre-feature colony called `old.sav` in scratch.

Inspect the captured menus, podium, gym and close views. Several shots step
native interactions under a paused camera. `live` captures running simulation.
The fixtures supply power and oxygen and control target arrival. Also check
natural attendance, traffic, scale and balance in a connected working colony
before drawing conclusions about longer play.
