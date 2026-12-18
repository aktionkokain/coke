# Develop Coke with an agent

Use [Coke](https://github.com/aktionkokain/coke) for the Windows proxy, shared host API and desktop tools. [Combat-Mission-Mods](https://github.com/aktionkokain/Combat-Mission-Mods) contains the profiles, default mods and catalog. You can work on the proxy alone. For cross-repository tasks, keep both folders side by side using these names.

~~~powershell
git clone https://github.com/aktionkokain/coke.git CokeRepo
git clone https://github.com/aktionkokain/Combat-Mission-Mods.git Combat-Mission-Mods
Set-Location CokeRepo
~~~

Open the existing checkout if you already have one. Give the agent access to the relevant source folders. Use [the skill index](../../skills/README.md) to find individual guides or [the script reference](../../skills/coke-scripts/SKILL.md) for working directories, parameters, generated files and verification.

## Agent prompts

Replace bracketed details, then paste one block into your coding agent from CokeRepo. The first three tasks stay offline. Add the final prompt separately for a live test.

### Make a native mod

~~~text
Read skills/coke-mod-overview/SKILL.md, skills/coke-develop-mod/SKILL.md and
skills/coke-testing/SKILL.md. Build an x86 Rust 2024 cdylib named [my-hud]
in ../Combat-Mission-Mods/mods using coke-fps as a reference and Coke's
shared coke-host crate. Target [game, storefront, version].

Show [rounded FPS in the upper left], visible on startup. Toggle it with
[F9] once per press. Check for key conflicts. If the hotkey service is
missing, keep drawing and log the limitation once. Use the existing host API.
Flag any unsupported requirements before changing the host.

Test the default, two toggles, unavailable services and invalid host input.
Run formatting, Clippy, tests and a locked x86 release build in the mod crate.
Report the DLL path, requirements covered and remaining manual checks.
Do not install, enable, launch or publish anything.
~~~

### Add a profile for a game build

~~~text
Read skills/coke-mod-overview/SKILL.md, skills/coke-profiles/SKILL.md and
docs/ai/PORTING.md. Check [title, storefront, version, executable path]
against ../Combat-Mission-Mods/profiles. I need [resize and accurate picking].
Use [existing redacted startup log path] if available.

If no profile matches, create an experimental INI in that external profiles
tree using only verified build facts. Preserve safe mode. List missing evidence
and leave uncertain sections out. Keep analysis local and exclude game files.
From CokeRepo run ./scripts/validate-profiles.ps1 -Path ../Combat-Mission-Mods/profiles.
Report the candidate path, validation results and features needing a live test.
Do not install tools, change the game, launch or submit a contribution.
~~~

### Fix a proxy or manager issue

~~~text
Read skills/coke-mod-overview/SKILL.md, skills/coke-testing/SKILL.md and
skills/coke-scripts/SKILL.md. Reproduce [steps] with a disposable fixture.
I expected [result] but observed [behavior] on [build]. Add a regression test,
make the smallest fix in the owning component and run its offline checks.
Preserve existing settings, consent and unsupported-build behavior.
Report the changes, commands, results and any skipped cases. Leave the game
and release files untouched. Do not publish.
~~~

### Launch and playtest

~~~text
Read skills/coke-launcher/SKILL.md and skills/coke-scripts/SKILL.md.
After offline checks pass, test [feature and expected behavior] only in
[isolated installation path] using [store or launcher]. Back up the files
that will change. Preview any proxy deployment first. Use only [approved
profile and DLLs]. Keep my main installation and saves untouched.

Use the visible launcher. If a synthetic Windows click fails, ask me to
click Play manually. Do not bypass input or security controls. Confirm the
game window and fresh coke.log entries before claiming startup. Check
[steps], exit normally and restore the original state. Report observed
results and anything you could not verify.
~~~

## Build from source

Use Windows, Rust stable 1.88 or newer, Visual Studio C++ build tools with the Windows SDK, and PowerShell 7. From CokeRepo run

~~~powershell
./scripts/build.ps1
cargo test --locked
~~~

The script adds the 32-bit MSVC target and builds `target/i686-pc-windows-msvc/release/opengl32.dll`. The [Rust host](../../crates/coke-host/src/lib.rs), [C header](../../crates/coke-host/include/coke_host.h) and [C fixture](../../tests/support/host_abi.c) define and check the native interface.

For desktop work see [Windows setup](../../desktop/README.md). For packaging see the [script reference](../../skills/coke-scripts/SKILL.md). The core packaging script replaces `dist/`. The sibling packaging script generates external archives. Review the diff and test evidence before proposing a change in the repository that owns the files.
