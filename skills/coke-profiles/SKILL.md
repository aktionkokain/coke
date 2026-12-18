---
name: coke-profiles
description: Create, validate or troubleshoot a Combat Mission build profile, including unknown builds, safe mode and ambiguous matches. See scripts/validate-profiles.ps1.
---

# Support one executable build

1. Record the exact executable basename, store, version, architecture and requested feature. Read `docs/ai/PORTING.md`, `src/profile.rs` and the sibling Combat-Mission-Mods profile examples. Distinguish the launcher's executable from the game.
2. Check for an existing match first. Compare SizeOfImage, PE timestamp and the optional .text FNV-1a hash. Packed and loaded images can differ. Use startup evidence from the intended build. A manual selection still requires a runtime match. Preserve safe mode on mismatch or ambiguity.
3. Work in `../Combat-Mission-Mods/profiles/<exact exe name>/<build>.ini`. Start with an experimental [profile] section only. Use an existing file for syntax. Never copy a different build's identity or offsets. Record any missing evidence instead of inventing fields.
4. Add optional sections separately, only when supported by evidence for this build. Use RVAs relative to the image base for addresses. Keep build-specific data out of Rust. Keep analysis under Coke's ignored `analysis/` directory and exclude executables, dumps and private paths from contributions.
5. From Coke run `./scripts/validate-profiles.ps1 -Path ../Combat-Mission-Mods/profiles` to check the full set for parse errors, folder mismatches and conflicting identities. Inspect the result and count. Offline validation cannot confirm live offsets.
6. Follow the [launch guide](../coke-launcher/SKILL.md). Check the fresh log for the selected profile, then verify only the features claimed. For resize support test drag, maximize, F11, restore and battle picking near the edges. Record any drift, missing features or safe-mode fallback. Keep untested work experimental.

Return the INI path, tested build, checks performed and remaining gaps. Share only the profile and redacted results in a proposed contribution to Combat-Mission-Mods.

See the [script reference](../coke-scripts/SKILL.md) for scripts/validate-profiles.ps1, including working directories, parameters, effects and checks.
