---
name: coke-contributor
description: Review Coke desktop changes and Combat-Mission-Mods catalog entries, packaging and rollback behavior. See index.py and desktop/build.ps1.
---

# Review a package

Read [the architecture map](../coke-mod-overview/SKILL.md) and [desktop instructions](../../desktop/README.md). Check the actual schema in `desktop/Packages.cs` and `desktop/Distribution.cs`. Follow user actions from `Window.cs` or `Wizard.cs` into the file plan. Test changes with a temporary installation.

Find a comparable descriptor in the sibling Combat-Mission-Mods checkout. Examples include `CMx2/<id>/mod.json` and `Combat Mission Black Sea/<id>/mod.json`. Check the unique ID, author, source, redistribution rights, target game, version, artifact and digest against the reviewed release. Keep title-specific assets scoped to their game.

- Native mod — match the ID and DLL stem, preserve existing settings and test disabled and enabled updates. A descriptor grants no consent. Use [the native guide](../coke-develop-mod/SKILL.md).
- Companion — verify the expected launcher basename is unique and the intended subtree extracts inside the app directory. Test missing and ambiguous launchers.
- Content — check destination, archive paths, conflicting options and restoration of pre-existing files. Reject path traversal and unexpected executable payloads. Treat metadata as data.

Run the [desktop checks](../coke-testing/SKILL.md). Test offline startup, bad hashes, interrupted writes and rollback. Record any missing fixture or skipped integration case. Keep publication separate from testing.

For Rust changes consult [Rust best practices](../rust-best-practices/SKILL.md) and, for concurrent I/O, [async patterns](../rust-async-patterns/SKILL.md). Keep callbacks on the threads required by the ABI.

See the [script reference](../coke-scripts/SKILL.md) for index.py and desktop/build.ps1, including working directories, parameters, effects and checks.
