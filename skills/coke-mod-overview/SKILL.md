---
name: coke-mod-overview
description: Trace Combat Mission Coke from the Windows installer to the Rust x86 proxy, profiles and mod callbacks. Use before selecting a repository or planning a change. See build.ps1 and package.ps1.
---

# Trace a feature

Start by recording the title, storefront, executable build, target behavior and how the user will recognize success. Identify the checkout that owns the change.

~~~mermaid
flowchart TD
  A["Combat-Mission-Mods catalog"] --> B["Desktop manager"]
  C["Coke release"] --> D["Setup wizard"]
  D --> E["Game directory"]
  B --> E
  B --> F["Standalone companion"]
  E --> G["opengl32.dll startup"]
  G --> H["Build identity check"]
  H --> I["Matched profile features"]
  H --> J["Safe mode"]
  G --> K["Opted-in native DLLs"]
  K --> L["CokeHost callbacks"]
~~~

- Coke owns the proxy, shared ABI, desktop tools and build checks. Follow startup in `src/lib.rs` and `src/init.rs`. Check `names.ini` for installed filenames and `src/config.rs` for defaults.
- [Combat-Mission-Mods](https://github.com/aktionkokain/Combat-Mission-Mods) owns default mods and profiles. Check its current tree for examples and metadata. A clean Coke checkout has no bundled profiles. A game install is a separate destination.
- For resize and picking, trace `src/window.rs`, `src/engine.rs` and `src/profile.rs`. A filename suggests candidates. Only the loaded image can confirm the build. Missing or ambiguous matches must keep engine writes disabled.
- For an overlay, trace `src/coke.rs` and `crates/coke-host/src/lib.rs`. A native DLL runs inside the game and needs explicit opt-in. Safe mode does not sandbox third-party code.
- For a manager issue, start at `desktop/Window.cs` or `desktop/Wizard.cs`, then follow package handling and file changes in `desktop/Packages.cs` and `desktop/Coke.cs`. A companion runs separately.

Choose the [mod](../coke-develop-mod/SKILL.md), [profile](../coke-profiles/SKILL.md) or [catalog](../coke-contributor/SKILL.md) guide. Run [offline checks](../coke-testing/SKILL.md) before an authorized [playtest](../coke-launcher/SKILL.md).

See the [script reference](../coke-scripts/SKILL.md) for build.ps1 and package.ps1, including working directories, parameters, effects and checks.
