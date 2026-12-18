---
name: coke-contributor
description: Trace Combat Mission Coke modules and add or review native mods, standalone companion apps, build profiles and desktop catalog entries.
---

# Start with the boundary you need

Read desktop/README.md and desktop/ARCHITECTURE.md. The runtime is Rust x86. The manager is C# WinForms on .NET Framework. A descriptor never grants consent.

```mermaid
flowchart TD
  A["desktop/catalog/*/mod.json"] --> B["desktop/build.ps1"]
  B --> C["Embedded index and release catalog.json"]
  C --> D["Packages.cs and Window.cs"]
  D --> E["Companion app directory"]
  D --> F["Game.Plan and Game.Install"]
  G["Wizard.cs"] --> F
  F --> H["coke_config.ini and profiles"]
  H --> I["src/profile.rs checks loaded image"]
  F --> J["coke DLLs and consent markers"]
  J --> K["src/coke.rs"]
  K --> L["crates/coke-host ABI"]
```

## Change one package

- For native mods start with mods/coke-fps. Check crates/coke-host/src/lib.rs for host size, ABI version and thread rules. Add the build entry in scripts/mods.ps1. Keep consent opt-in. Match the descriptor ID to the DLL stem.
- For an independent companion copy desktop/catalog/cmbs-roguelike/mod.json. Use the author's release repository and exact executable basename. Check upstream permissions, launcher and ZIP structure. Do not copy game assets into this repository.
- For a game profile follow docs/ai/PORTING.md. Check profiles/<exe>/<build>.ini, src/profile.rs and the release packaging script. Explicit selection still requires a runtime identity match.
- For a new installation layout, design a dedicated installer and rollback test. Never interpret descriptor text as commands.

## Rust review

Use rust-best-practices for fallible input handling, ownership, tests and Clippy. Consult rust-async-patterns for genuine concurrent I/O. Keep rendering and host callbacks on their specified threads. Bound queues, preserve cancellation and avoid locks across await. Do not add a runtime to a DLL hook just to use async.

Run cargo test --locked and cargo clippy --locked --target i686-pc-windows-msvc --lib. From desktop run ./build.ps1 -Test and then ./build.ps1. Check both the offline and GitHub catalogs. Never change a live game during automated tests.
