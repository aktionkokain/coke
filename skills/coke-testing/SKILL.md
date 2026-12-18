---
name: coke-testing
description: Choose and run offline checks for the Coke proxy, native DLLs, external profiles and Windows desktop manager before a playtest. See scripts/build.ps1 and desktop/build.ps1 -Test.
---

# Test the changed component

Use Windows, PowerShell 7, Rust stable with the x86 MSVC target and Visual Studio C++ build tools. Start at the Coke root. Check each exit code and stop on failure. Use a disposable checkout for commands that regenerate tracked artifacts.

## Proxy and shared ABI

~~~powershell
cargo fmt --check
cargo clippy --locked --all-targets --release -- -D warnings
cargo test --locked
cargo build --locked --release
./scripts/check-no-engine-addresses.ps1
~~~

For ABI changes also check the shared crate with `cargo fmt --check --manifest-path crates/coke-host/Cargo.toml` and `cargo clippy --locked --manifest-path crates/coke-host/Cargo.toml -- -D warnings`. Follow `.github/workflows/ci.yml` for the x86 host smoke test and C fixture. Check the exported signatures and prefix sizes together.

## Standalone mod

From the mod's own crate, generate a lockfile once for a new project. Run these checks there. The proxy's test command does not cover an independent crate.

~~~powershell
cargo fmt --check
cargo clippy --locked --target i686-pc-windows-msvc --all-targets --release -- -D warnings
cargo test --locked --target i686-pc-windows-msvc
cargo build --locked --release --target i686-pc-windows-msvc
~~~

Inspect the test count. Test the actual callback logic with a fake host, including absent services and duplicate toggles.

## Profiles and desktop

From Coke, run `./scripts/validate-profiles.ps1 -Path ../Combat-Mission-Mods/profiles` for [profiles](../coke-profiles/SKILL.md). From `desktop/` with .NET Framework 4.8 and prepared distribution inputs, run `./build.ps1 -Test`, then `./build.ps1` to restore the normal binaries. Inspect `Tests.cs` and output for skipped installation checks. Use temporary folders for install, disable, rollback and settings preservation tests.

Record commands, results, skipped checks and output paths. Offline checks do not authorize deployment. Use the [launcher guide](../coke-launcher/SKILL.md) only for an authorized live test.

See the [script reference](../coke-scripts/SKILL.md) for scripts/build.ps1 and desktop/build.ps1 -Test, including working directories, parameters, effects and checks.
