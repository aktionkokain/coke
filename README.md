<div align="center">

# Combat Mission Coke

**Experimental DLL proxy for Combat Mission games**

Resizable window, borderless `F11` fullscreen, live UI re-layout, alt-tab without a black flash, FPS counter, process tuning, native mod loader.

[![Rust](https://img.shields.io/badge/rust-1.88%2B-b7410e?style=flat-square&logo=rust&logoColor=white)](docs/user/DEVELOPING.md#build-from-source)

[Install](docs/user/INSTALL.md) &middot; [Configure](docs/ai/CONFIG.md) &middot; [Features](#features) &middot; [Profiles](#profiles) &middot; [Submods](#submods) &middot; [Build](docs/user/DEVELOPING.md#build-from-source) &middot; [Findings](docs/ai/FINDINGS.md) &middot; [Porting](docs/ai/PORTING.md) &middot; [Changelog](docs/meta/CHANGELOG.md)

<img src="assets/windowed.png" alt="Combat Mission: Black Sea running in a resizable window" width="900" />

</div>

> [!WARNING]
> Coke is experimental. Profiles and default mods are distributed separately through [Combat-Mission-Mods](https://github.com/aktionkokain/Combat-Mission-Mods). Without a matching profile the proxy runs in safe mode. [Copy an agent prompt](docs/user/DEVELOPING.md#agent-prompts) to check your build or create a profile.

<div align="center">

## Features

|  | State |
|---|---|
| Framed, resizable window (`window_scale`) | Working |
| Borderless fullscreen, `F11` toggle | Working |
| Maximize, restore, live drag-resize | Working |
| Engine UI re-layout after a resize | Working with a matching profile |
| Battle scene position and click-to-unit picking | Working with a matching profile |
| Alt-tab without the black flash | Working |
| FPS counter and frame cap | Working |
| Process priority, affinity and worker boost | Working, optional |
| Native `coke/` mod loader | Working |
| `coke-prof` frame, thread and GL profiler | Working |
| `cokelos` terrain line-of-sight overlay | Experimental, off by default |
| Other Combat Mission titles | Safe mode until a profile matches |

</div>


<div align="center">

## Quick start

[Install Coke](docs/user/INSTALL.md) &middot; [Configure the proxy](docs/ai/CONFIG.md) &middot; [Use the Windows manager](desktop/README.md)

</div>

## Develop with an agent

Start with the [copy-and-paste prompts](docs/user/DEVELOPING.md#agent-prompts). Fill in the game build, requirements and expected result. Run offline tests first, then use the separate launch prompt for an isolated playtest.

- [Build a native mod](docs/user/DEVELOPING.md#make-a-native-mod) or [add a profile](docs/user/DEVELOPING.md#add-a-profile-for-a-game-build).
- [Fix a proxy or manager issue](docs/user/DEVELOPING.md#fix-a-proxy-or-manager-issue) or [launch and playtest](docs/user/DEVELOPING.md#launch-and-playtest).
- Browse [all skills](skills/README.md), the [architecture graph](skills/coke-mod-overview/SKILL.md) and [script commands and side effects](skills/coke-scripts/SKILL.md).

## Profiles

Check the [external profile collection](https://github.com/aktionkokain/Combat-Mission-Mods/tree/HEAD/profiles) for your exact game and storefront build. The proxy checks the loaded executable at startup. Look in `coke.log` beside the game for the result. Submit new profiles to Combat-Mission-Mods.

## Submods

The [external mod sources](https://github.com/aktionkokain/Combat-Mission-Mods/tree/HEAD/mods) include an FPS counter, profiler, native range preview and camera controls. Review each mod's compatibility and enable trusted DLLs through the [manager](desktop/README.md). Native code runs inside the game.

<div align="center">

## Combat Mission Rust Rewrite
Out of this repo, but related.

| Title | Total Functions | Rewritten | Spent |
|---|---|---|---|
| Black Sea | 15,021 | 322 | $0.5 |
| Cold War | 25,594 | 0 | $0 |
| Shock Force 2 | 25,466 | 0 | $0 |

Counts are Ghidra procedure counts for the local executables, excluding imported
functions. They include local thunks and statically linked library code.

</div>

<div align="center">

Support the project including a FULL rewrite of the Combat Mission Engine: [Donations](docs/DONATIONS.md) &middot; aktionkokain@gmail.com

</div>

## Windows setup and catalog

See [desktop/README.md](desktop/README.md) for the setup wizard, mod manager, companion ZIPs and catalog contribution workflow. The [contributor map](skills/coke-contributor/SKILL.md) traces the manager and runtime. Build from the desktop folder with PowerShell 7 and ./build.ps1. Existing GitHub releases may predate the desktop tools.
