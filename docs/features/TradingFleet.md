# Player trading fleet

Implemented in 1.5.0 on November 21, 2026. Values below are a first balance pass;
actual runtime verification and remaining limits are recorded in [the plan](../PLAN.md).

## Player flow

1. Buy Orbital Shipbuilding and Solid Propellant patents from ordinary traders.
2. Manufacture rocket parts and solid fuel with engineers in the Factory.
3. Build a Trading Port after a Starport. This separate exterior building
   reuses the native Starport shell with restrained identification markings.
   Visiting traders, colonists, and visitors continue using their usual pads.
4. Assemble a reusable trading ship at the port. Its native merchant-ship
   appearance is randomly selected once and saved permanently.
5. Select exports, fuel, commission and optional preferred returns. Dispatch
   starts loading; any goods left aboard are included in the next sale.
6. The ship trades for its fuel-funded duration, then returns to any available
   operational Trading Port. Occupied, disabled, destroyed, or unpowered ports
   cannot receive it. It waits safely in orbit if none is available.
7. Receive coins on landing. Unload individual stacks, unload all, or resell.

## Initial economy

| Investment | Initial cost |
| --- | --- |
| Orbital Shipbuilding patent | 1,600 coins before merchant commission |
| Solid Propellant patent | 1,200 coins before merchant commission |
| Trading Port | 30 metal, 20 bioplastic, 12 semiconductors; 8 kW |
| Rocket Parts Workshop | 6 metal, 4 bioplastic, 3 semiconductors; 3 kW |
| Solid Fuel Press | 4 metal, 4 bioplastic, 2 semiconductors; 2 kW |
| Rocket part | 2 metal, 1 bioplastic, 1 semiconductor; 360 engineer-work seconds |
| Solid fuel | 1 metal, 1 bioplastic, 1 medicinal plant; 240 engineer-work seconds |
| Trading ship | 12 rocket parts, 10 metal, 6 bioplastic, 8 semiconductors; two powered colony days |

The hold takes 30 units. A separate fuel reserve takes 1–6 fuel units; each
funds one colony day of trading, including the return reserve. Assembly pauses
without power. Flight timers use simulation time, so pausing and game speed
work normally.

Commission means the ship's selling markup, configurable from 0% to 50%.
Higher commission pays more for each sold unit but attracts fewer buyers.
Longer trips increase the chance of selling cargo and consume more fuel.
Unsold goods return; fuel is spent. Each draw has a 25% chance of settling
the remaining balance in coins. Otherwise an affordable physical good (not
propellant) fills a free slot at native value plus 15%, rounded up. Preferred
types each have five times the weight of an ordinary type. Any balance left
when the hold fills or nothing is affordable returns as coins.

Voyage outcomes use a saved seed and a manifest fixed at departure. Reloading
must not reroll markets, reset ship appearance, or duplicate either cargo or
coins. No resources are generated merely for owning an idle ship.

## Implementation and acceptance

Separate content registration/art, cargo handling, native ship presentation,
deterministic market calculation, fleet lifecycle/persistence, and management
UI. Keep persistent type IDs stable and preserve the current mod's features.

Check manufacture unlocks and inputs, ship assembly, material conservation,
normal cargo handling, cancellation, commissioning effects, barter, occupied
ports, alternate return ports, pause/outages, and old-save loading. Save/restart
during assembly, loading, outbound flight, trading, and return. Verify ship
identity and exactly-once unloading. Inspect native models/icons in actual
menus and running simulation. Protect the player's current session and files.

The initial user session was preserved. After it closed, protected disposable
colony, old-save, physical hauling, and fresh-process flight tests were completed.
See the plan and [test guide](../../tests/TradingFleet/README.md) for their scope.
