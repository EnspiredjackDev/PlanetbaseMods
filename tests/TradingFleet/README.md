# Trading fleet checks

These sources are excluded from the playable plugin.

## Pure economy and save format

```bash
python3 tests/TradingFleet/run_checks.py
```

This compiles the real `TradingMarket.cs` and `TradingFleetState.cs` with the
retained tests. It uses a disposable Proton prefix, runs no game, and leaves
results and source hashes under `build/tests/TradingFleet/`. Checks cover
conservation, capacity, weighted barter, retained cargo, legacy purchases,
commission/duration tradeoffs, deterministic outcomes,
quantity splitting/order, metadata, malformed saves, atomic writes, all fleet
phases, culture independence, and a separate-process snapshot round trip.

## Disposable game checks

Follow [the testing runbook](../../docs/TESTING.md): preserve the active user
session, back up player saves/settings/profile, and track installed diagnostics.

```bash
python3 tests/TradingFleet/build_runtime.py
```

This compiles `RuntimeChecks.cs` and the optional hauling, art, and flight
helpers. It only writes `build/tests/TradingFleetRuntimeChecks.dll`.
It does not install or launch anything. Extra diagnostic references include
Unity's screen capture, animation, and particle modules.

With the game closed, install **only** that diagnostic DLL beside the playable
plugin. Create `TradingFleetRuntimeChecks.path` beside it, containing an
absolute Windows scratch path outside the player's Planetbase directory.
Create `phase.txt` inside scratch with one of these values:

| Phase | Purpose |
| --- | --- |
| `new` | Starts a disposable colony; checks registration, patents, real machine production, all six native styles, ship construction, loading/cancellation, and departure. Stages retained metal and a preference alongside a partial delivery. Writes `trading-fleet.sav` and `expected.xml`. |
| `reload` | Fresh-process comparison of the saved fleet, machines, resources, native IDs, and patents. Checks blocked/alternate return ports, barter, selective unloading, resale cancellation, rapid export clicks, art comparisons, and physical hauling. |
| `hauling` | Loads the same original fixture and checks it before running only physical hauling. Useful when iterating on the logistics diagnostic. |
| `old` | Loads an untouched copy named `old.sav`; verifies compatibility without free ships or new patents. |
| `flight-save` | In a **new separate scratch directory**, stages four native flight/door states and writes a dedicated save plus `flight-expected.xml`. |
| `flight-reload` | Fresh-process comparison of that flight fixture, including identity, pose, native timers, targeters, blockers, and callback counts. |

Use `scope.txt` containing `full` (the default). `content` intentionally runs a
smaller production-only test; its result is not full feature acceptance.
`new` and `flight-save` refuse to overwrite their fixture saves. The harness
claims only a title-screen session, suppresses that session's autosaves, and
permits saving only to its explicit scratch path. This does not replace backups.

The content/market integration fixtures finish buildings and deliver some
reserved crates through controlled arrival callbacks. `HaulingChecks` separately
observes real carrier pickup, movement, unload, and delivery without calling those
AI actions directly. It provides flat exterior sites, a native Airlock
prerequisite, and scoped diagnostic power. It checks ordinary trader delivery
alongside two owned ships, disabled-port behavior, and cancellation/recovery.
It runs last because it unpauses the disposable colony; that result is not saved.

Native flight controls need small integration steps. The retained harness uses
0.05 seconds; an earlier artificial 0.25-second step produced a landing timeout.
The flight diagnostic explicitly stages animation clocks while paused to test
state restoration; that is distinct from real-time animation timing.

Results, assertions and captures use unique names. A screenshot request is not
visual acceptance: inspect the actual image. Some automated exits have produced
native shutdown dumps after `Application quitting`, as recorded in the plan.

After testing, remove only the tracked diagnostic DLL/path file, restore
test-changed player files from the backup, verify their hashes, and launch
normally with only the intended playable plugins. Use `./install.sh` to update
the playable DLL and its ownership record.
