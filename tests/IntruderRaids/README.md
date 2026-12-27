# Dynamic Intruder Raids checks

Run `bash tests/IntruderRaids/run_checks.sh` for the standalone checks. They use
the production rules, Proton's Mono compiler and a disposable prefix. They
cover every percentile and cap, the first two attacks, both landing orders,
recovery, saved progress, malformed metadata and disabling during an approach.

## In-game checks

Follow the [testing runbook](../../docs/TESTING.md) to protect player data,
install Tweaks and compile `RuntimeChecks.cs` separately. Add Unity's IMGUI,
TextRendering, ImageConversion and ScreenCapture modules. Stage only
`IntruderRaidsRuntimeChecks.dll` and a matching `IntruderRaidsRuntimeChecks.path`
containing the absolute Windows path of a disposable phase directory.
Record both hashes. Change phases only with the game closed.

Each phase loads a copy called `colony.sav` in its own directory. Start with
a class D colony with 300–399 colonists, 70 armed guards, an operational
Security Console, two free landing sites near different airlocks, no existing
attackers and no raid history. Leave the console unstaffed for `approach`.
Turn off other incoming traffic for this fixture. The harness
marks a native flight as hostile, sets Prestige to 900 and seeds the
assault roll. Enhanced cases simulate six previous defences. These checks
exercise real landings and combat, without waiting for the normal attack timer.

| Directory | Check |
| --- | --- |
| `ordinary` | First colonist ship keeps the native count and starts tracking the encounter. |
| `approach` | With all features enabled, exercise the ninth title switch twice via simulated button results. Check two visitor ships, then save `incoming.sav`. |
| `battle` | Copy `approach/incoming.sav` to `battle/colony.sav`. Check both ship IDs, 20 arrivals, native detection and one resolution. |
| `landed` | Copy `battle/landed.sav` to `landed/colony.sav`. Check the 20 live intruders resume without another landing. |
| `warning` | Staff a console with a native guard interaction. Check for one warning and save `warned.sav`. Verify two posts, running speed and animation, arrival before touchdown, disguise, combat and release. |
| `resume` | Copy `warning/warned.sav` to `resume/colony.sav`. Check the watch resumes without a repeat warning, then run the same battle checks. |
| `cancel` | Load another copy of `warning/warned.sav` with raids switched off. Verify there are no orders or repeated warnings and the landing uses ordinary numbers. |
| `art` | Leave **one** free landing site in the scratch colony. Verify one guard post and 20 arrivals. Pause for HUD-free captures of the passengers disembarking. |
| `off` | Start with the raid switch disabled. Check for a single ordinary visitor flight, no tracking and no raid help link. |

Launch each phase through Steam, check `assertions.log` for `ALL PASS` and
inspect the captures and player log. The harness blocks autosaves and writes
only to scratch. Restore the original feature settings, remove the diagnostic
files, verify player hashes and check a normal Steam launch.
