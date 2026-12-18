---
name: coke-scripts
description: Choose build.ps1, package.ps1, validate-profiles.ps1, deploy.ps1 or index.py for Coke and Combat-Mission-Mods. Check arguments, generated files and side effects before running.
---

# Script reference

Use PowerShell 7 on Windows. Keep sibling checkouts named `CokeRepo` and `Combat-Mission-Mods`. Run each command from the directory in its heading. Inspect existing changes first and use a disposable checkout for package tests. Check every exit code before continuing.

## CokeRepo

| Command | When and effect | Check |
| --- | --- | --- |
| [./scripts/build.ps1](../../scripts/build.ps1) | Build the proxy. Adds the i686 MSVC Rust target if absent and runs a locked release build. | Confirm a fresh `target/i686-pc-windows-msvc/release/opengl32.dll`. |
| [./scripts/check-no-engine-addresses.ps1](../../scripts/check-no-engine-addresses.ps1) | Scan Rust source after engine changes. Read-only heuristic. | Investigate each flagged literal. Also review changed offsets manually. |
| [./scripts/validate-profiles.ps1](../../scripts/validate-profiles.ps1) `-Path ../Combat-Mission-Mods/profiles` | Run the ignored offline Cargo validation test on an INI tree. The default is the sibling profiles directory. Temporarily sets COKE_VALIDATE_PROFILES and writes build outputs. | Verify the test ran and passed on the intended set. |
| [./scripts/package.ps1](../../scripts/package.ps1) | Build a core release. `-SkipBuild` reuses the existing release DLL. **Replaces the entire dist directory** with proxy, default INI and SHA256SUMS.txt. | Compare both file hashes to the manifest. No profiles or mods belong here. |
| [./scripts/deploy.ps1](../../scripts/deploy.ps1) `-GameDir 'D:\TestGame' -Exe 'CM Black Sea.exe' -Preview` | Preview only after building. Omit -Exe to pick the first sorted CM executable. Without -Preview this overwrites the proxy, adding a default INI if no current or legacy config exists. -ResetConfig forces the default. | Verify the path, hashes and config decision. Follow [isolated launch](../coke-launcher/SKILL.md) before any writes. This script neither installs profiles nor starts the game. |

Dot-source [names.ps1](../../scripts/names.ps1) with `. ./scripts/names.ps1`, then use `Get-CokeNames -Path ./names.ini` to check shared filenames without installing anything.

For offline range comparison only, [match-range-rvas.py](../../scripts/match-range-rvas.py) accepts a reference image, its profile and a target image in order. Use the dependency pinned in [requirements-dev.txt](../../scripts/requirements-dev.txt). It prints candidates without editing profiles. Check the matcher with `python -B tests/support/test_range_matcher.py`. Never treat candidate rankings as verified offsets.

## CokeRepo/desktop

After core packaging, run [./build.ps1](../../desktop/build.ps1) `-Test -Dist ../dist` with .NET Framework 4.8. The default -Dist is ../dist. It overwrites CokeSetup.exe with a test executable and runs the suite. Check for skipped fixtures. Run `./build.ps1` again without -Test to produce CokeSetup.exe and CokeManager.exe. Both builds call [icon.ps1](../../desktop/icon.ps1), which recreates Coke.ico from coke_bottle.png. Check both executable names and icons.

## Combat-Mission-Mods

Use the [catalog checkout](https://github.com/aktionkokain/Combat-Mission-Mods) for these commands.

1. For native changes, inspect `scripts/mods.ps1` with `. ./scripts/mods.ps1` then `Get-CokeMods`. Check crate names, DLL stems, optional configs and ShipConsent. Review archive markers separately from user opt-in.
2. After native or profile changes run `./scripts/package.ps1`. It validates external profiles, builds the listed x86 mods under the sibling CokeRepo target, checks ZIP entries and writes mods, coke-mods.zip and PROFILES.zip under core. Use `-OutputDirectory 'D:\Scratch\CokePackage'` for a disposable output. Check entry names and consent contents. The indexer always reads core, so a scratch build leaves the real index inputs unchanged.
3. After packaging into core or changing descriptors run `python index.py` with Python 3.11+ and assertions enabled. It reads both archives and the CMx2 and title descriptor trees, updates native hashes in the index, checks available content archives and overwrites core/catalog.json and core/SHA256SUMS.txt. Verify entry count and IDs, check missing content assets separately, and compare `Get-FileHash -Algorithm SHA256 core/catalog.json,core/PROFILES.zip,core/coke-mods.zip` with the manifest.
4. Only for a profiler symbol refresh, `python scripts/gen_prof_symbols.py '<matching executable>'` reads local analysis/decompiled/functions and rewrites mods/coke-prof/src/symbols.rs. Review the fingerprint and symbol diff and rebuild the profiler before packaging.

None of these commands publishes a release.

## External distribution

In Combat-Mission-Mods, inspect index.py and run it with Python 3.11 after descriptor changes. The release script checks core checksums and package files. From that checkout use ./scripts/publish.ps1 -Tag v1.0.1 -VerifyOnly to validate without uploading. Substitute the intended new version. Omitting -VerifyOnly uses authenticated GitHub CLI to create or resume a draft, upload files and publish it as latest. Only run that form for an authorized release.

### Check a public content release

Use ./scripts/check-mod-release.ps1 -Tag v1.0.0 from Coke with GitHub CLI and a matching sibling Combat-Mission-Mods checkout. This read-only check paginates release assets and compares SHA-256 digests with the published catalog. Add -UploadMissing only when authorized to publish the missing packages. Existing files are never overwritten. After a network failure rerun the same command.

For an offline install and archive test of every local content pack, set COKE_TEST_ALL_PACKS=1 in the environment and run ./build.ps1 -Test from desktop. This requires the sibling library with its assets. The tests operate on temporary directories.
