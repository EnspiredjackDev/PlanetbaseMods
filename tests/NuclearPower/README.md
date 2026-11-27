# Nuclear runtime diagnostic

Follow [the protected-data runbook](../../docs/TESTING.md) first. Compile with
`python3 tests/NuclearPower/build_runtime.py`; this only builds
`build/tests/NuclearRuntimeChecks.dll`, never installs or launches it.

With Planetbase closed, install the playable mod normally and copy only that
diagnostic DLL into `BepInEx/plugins`. Beside it, write
`NuclearRuntimeChecks.path` containing the absolute Windows path to protected
scratch outside the player's Planetbase directory. Back up and hash all player
saves/settings/profile before testing. The harness disables autosaves and
allows only its explicit scratch `nuclear.sav`.

Set `phase.txt` inside scratch and launch from Steam separately for each phase:

| Phase | Coverage |
| --- | --- |
| `new` | Esc, patent delivery, locked/unlocked native menus, processor placement, costs, Driller-only mine search/work/output, exact rod recipe, pauses, reactor fuel/cooling/condition and a full save. Refuses an existing fixture. |
| `reload` | Fresh-process IDs, active/reserve fuel, progress, ingredients, patent and no duplication. Connected native grid loses/restores cooling; cost/refund previews; malformed metadata. |
| `old` | Load an untouched copied existing save as `old.sav`, with no free patent/reactor. |
| `hauling` | New colony, native flat-ground reactor placement next to linked support fixtures, autonomous Carrier pickup/delivery during blackout and Constructor spare repair. |
| `art` | Load `nuclear.sav`, arrange on clear terrain without saving, capture reactor/mine/processor and native/custom 64px/32px/dimmed icon comparisons. |
| `placement` | Repeat reload/grid checks, scan actual terrain for valid native uranium-mine placement, reject flat ground and build its exterior connection. |

Logs/results/screenshots use timestamps. Inspect captures rather than assuming
`ALL PASS` establishes visual quality. Diagnostic fixture construction bypasses
material costs and controls work steps; hauling uses running native AI. This
does not substitute for manual mouse workflows or long-term economy balancing.

Afterward remove only the recorded diagnostic DLL/path, compare player files
with the backup, check installed plugin ownership/hash, and verify a normal
Steam launch. Keep useful captures under `build/evidence/NuclearPower`.
