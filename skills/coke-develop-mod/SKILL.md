---
name: coke-develop-mod
description: Implement or review an opt-in Combat Mission Coke native mod with the Rust CokeHost ABI, HUD drawing, hotkeys and isolated tests. See scripts/mods.ps1 and scripts/package.ps1 in Combat-Mission-Mods.
---

# Build a native mod

1. Write down what appears, when, default state, key bindings, supported games and behavior when a service is absent. Check the proxy's configured hotkeys and other enabled mods for conflicts. For a standalone tool or asset pack, use the [catalog guide](../coke-contributor/SKILL.md).
2. Locate the FPS sample in Combat-Mission-Mods. Create an independent Rust 2024 library in the requested source tree with `crate-type = ["cdylib"]`. Point the `coke-host` dependency at this checkout's `crates/coke-host` using a relative path from the new manifest. Keep the Cargo lockfile. Build explicitly for i686 even outside Coke.
3. Match the exports in `crates/coke-host/include/coke_host.h`. In Rust use `#[unsafe(no_mangle)]` and `extern "system"`. In `coke_init` use `CokeHost::copy_from_raw`, decline with zero on an incompatible prefix, and check version, size and optional function pointers before using extensions. Register hotkeys and select layers synchronously during init.
4. Draw world geometry in `coke_frame` and text in `coke_hud`. Keep GL on the presentation thread. Hotkeys run on the watcher and `coke_tick` can run concurrently. Use an atomic flag for a toggle. Publish bounded snapshots for larger data. Keep disk access and blocking waits out of rendering.
5. Handle rejected registration and missing capabilities explicitly. Test formatting, toggle transitions, empty data and unsupported hosts with fake callbacks. Never guess engine addresses for missing services. Document any necessary host extension separately.

Run the [mod checks](../coke-testing/SKILL.md). Report the exact DLL stem, settings and required host capabilities. The loader checks top-level `coke/<stem>.dll` beside the game and `coke/user_consent_<stem>.txt`. Keep new mods opt-in. Check ShipConsent in the sibling manifest before packaging. Replacing an enabled DLL keeps its authorization. Review the binary before an [isolated launch](../coke-launcher/SKILL.md).

See the [script reference](../coke-scripts/SKILL.md) for scripts/mods.ps1 and scripts/package.ps1 in Combat-Mission-Mods, including working directories, parameters, effects and checks.
