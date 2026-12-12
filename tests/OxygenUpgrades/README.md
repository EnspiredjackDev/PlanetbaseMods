# Oxygen generator checks

Follow the [testing runbook](../../docs/TESTING.md) for process checks,
player backups, Steam launches and cleanup. The diagnostic takes over the
session, disables autosaves, allows only its own scratch save and quits.

1. Copy two desert saves to an empty scratch directory outside player data.
   `early.sav` needs a finished generator and fewer than 100 colonists with
   no Century milestone. `late.sav` needs Century, one small and at least two
   large working generators, free metal and bioplastic, and no free
   semiconductors. Use a connected, low-oxygen large generator near crowded
   rooms, enough haulers for multiple simultaneous deliveries and at least
   one available Engineer or Constructor bot.
2. Run `python3 tests/OxygenUpgrades/build_runtime.py` and stage only
   `build/tests/OxygenRuntimeChecks.dll` and an `OxygenRuntimeChecks.path`
   file containing the scratch directory's absolute Windows path under
   `BepInEx/plugins`. Record their hashes.
3. Set `phase.txt` inside scratch to one phase per full Steam launch. Wait for
   `ALL PASS` in the timestamped log and check the game log before restarting.

| Phase | Checks |
| --- | --- |
| `early` | Supply enough materials and check the population lock. |
| `haul` | Order the first large upgrade while short. Run normal hauling until at least one crate is delivered with another in transit. Write `partial.sav` and `delivery.txt`. |
| `resume` | Reload `partial.sav`, check stored and carried crate IDs, supply loose chips and let the colony deliver them and assign a builder. Save `building.sav` and `work.txt` after four seconds of work. |
| `finish` | Restore the builder, full order and exact progress from `building.sav`. Let normal gameplay finish the level and release the worker. |
| `late` | Use controlled deliveries and builder arrivals to check both roles, interruptions, cancellation during construction, trade and surplus guards, exact costs, repeated clicks, all eight levels, colony totals and outages. Save `upgraded.sav` and test removing a generator with an unfinished order. |
| `reload` | Restore `upgraded.sav` in a fresh process. Check levels, utility demand, material and coin totals, an untouched generator and fallback for invalid metadata. |

The diagnostic calls button delegates directly. The `haul`, `resume` and
`finish` phases use normal colony AI. The `late` phase supplies test crates
and calls arrival rules and construction updates directly for timing checks.
Remove both diagnostic files, verify player hashes and verify a regular
launch as described in the runbook.
