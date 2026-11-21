# Local game reference

`il/Assembly-CSharp.il` is the existing local IL disassembly, moved from the
old root file named `out`. Search it to understand game types and methods
before writing patches. It is reference material, not runtime code.

The disassembly is a generated snapshot and may become stale after a game
update. Compare important behavior with the currently installed
`Planetbase_Data/Managed/Assembly-CSharp.dll`.

`il/` is ignored by Git. Do not commit or distribute the full disassembly or
copy proprietary game assemblies into the project. Preserve small engineering
notes and reproducible research tools in `docs/` and `scripts/` respectively.
