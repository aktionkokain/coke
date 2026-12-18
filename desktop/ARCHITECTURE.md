# Coke architecture review

## Implementation status

The active [architecture map](../skills/coke-mod-overview/SKILL.md) follows the repository split. Mod sources and profiles now live in Combat-Mission-Mods. The Windows client reads a checksummed catalog, enforces extraction limits, records native versions with their hashes, and stages native and INI changes through Transaction.cs. Selecting an installation offers recovery if a transaction was interrupted. Each external content package commits separately. A failure during a multi-package operation can leave earlier packages installed. Live game timing and power-loss behavior still need testing.

## Original review before the split

Static review of the Rust tree at `D:\coke` and the adjacent C# manager sources. Runtime performance and recovery behavior remain unmeasured.

**Keep the process boundary and synchronous rendering model.** The most useful next investment is a tested release contract. It would let new mods and game builds ship with fewer manager changes.

## What crosses the boundary

The WinForms manager stages files before launch. `Coke.cs` verifies four assets against SHA256SUMS.txt, indexes profiles and mods, and applies a change plan with backups. Disabling a mod removes its consent marker and leaves its DLL and settings installed. The proxy loads in the game process, checks the loaded build and discovers opted-in DLLs under `coke/` (`src/lib.rs`, `src/profile.rs`, `src/coke.rs`). A consent marker authorizes a filename. Replacing the binary under that name retains authorization. Show changed mod versions or hashes before applying an update.

## Priorities

1. **Test compatibility across both projects.** `Catalog.MatchGame` hashes the executable on disk and has a Black Sea Steam exception. The runtime sees the loaded image. Preserve the distinction between confirmed matches, candidates awaiting startup checks, and manual overrides. Return the status with each match instead of mutating `PendingRuntimeCheck`. Add synthetic fixtures for exact, ambiguous, malformed, Steam candidate and unsupported builds. Keep real-game smoke tests separate because `Tests.cs` currently requires an installed Black Sea executable.
2. **Publish mod metadata once.** `scripts/mods.ps1` explicitly maps package names, DLL stems and settings. `Game.Plan` guesses the INI name by replacing underscores with hyphens. Generate a versioned release manifest from the packaging list with explicit filenames, minimum host API and hashes. Include it in checksum verification. Have CI open the resulting package with the manager and check enable, disable and settings preservation. Keep user opt-in separate from packaging defaults.
3. **Make interrupted installs recoverable.** `Game.Apply` uses an in-memory undo stack. A process exit loses the stack, and a failed undo can interrupt the rest. Stage files first, record destinations and backups in a durable journal, and offer recovery at next startup. Test failures after each write and during restoration.

## Concurrency and growth

In `src/coke.rs` each frame and HUD callback runs serially on the presentation thread. Tick callbacks share a separate serial worker. One slow renderer consumes frame time and one slow tick delays subsequent mods. Use existing callback timings to measure each cost as mod counts grow. Publish bounded, immutable snapshots from workers and let rendering consume the newest complete snapshot without waiting. Keep GL calls on the presentation thread. There is little reason to add an async runtime to these callbacks.

In `Window.cs`, GitHub refresh already runs off the UI thread. Local catalog loading, matching and installation can still block input (`Window.cs`, `Wizard.cs`). Run expensive scans and hashing in background tasks, use cancellable network I/O and serialize writes per installation. Cancel before committing or finish rollback. `Catalog` retains expanded entries in memory with a per-entry limit. Add total byte and entry limits before supporting larger bundles.

## Rust maintenance and onboarding

Keep the append-only `CokeHost` ABI in `crates/coke-host/src/lib.rs` and its version and size checks. The host constant is 8. Link onboarding directly to that definition and clarify the README's v4 profiler reference. Narrow `src/lib.rs` wildcard re-exports incrementally, beginning with profile parsing. Keep unsafe memory access behind small wrappers with explicit lifetime, thread and pointer requirements. Both Cargo profiles abort on panic, so reject malformed input through normal errors.

For a first mod, start with `mods/coke-fps`, read the host thread rules, register the package in `scripts/mods.ps1`, then follow `.github/workflows/ci.yml` for x86 builds, lint and ABI checks. Add a short contributor index linking these steps, `docs/user/DEVELOPING.md`, `docs/ai/PORTING.md` and the profile validation scripts. Mark experimental directories explicitly. For example, `mods/coke-los` exists outside the four bundled entries, so the bundled CI loop skips it.
