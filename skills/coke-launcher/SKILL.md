---
name: coke-launcher
description: Playtest Coke on Windows and troubleshoot a launcher that stays open after Play or an ignored synthetic click. See scripts/deploy.ps1 -Preview.
---

# Verify a launch

1. Confirm live testing is requested and identify the exact game, storefront and isolated test installation. Prefer a supported separate install or test environment with disposable saves. A store shortcut may point back to the main game. Verify its target before changing files. If isolation is unavailable, finish offline checks and give the user the manual steps below.
2. Close the game normally. Record the pre-test files, hashes, settings, consent state and log timestamp. Back up files that may change outside the game folder. Stage only the reviewed proxy, relevant external profile and intended mod. Enable only the agreed DLL through the normal opt-in flow. Preserve unrelated files.
3. Start through the supported storefront or launcher in an interactive Windows session. Inspect the visible window, title and enabled Play button. Use the actual interactive UI. Synthetic Windows clicks can be ignored even when the automation reports success. Wait for a game window and a fresh startup entry in `coke.log` beside the intended executable.
4. If the launcher stays open, check for a visible prompt, update or already-running game. Avoid repeated clicks and duplicate processes. Ask the user to click **Play** manually and report when the main menu appears. Leave login, license and security prompts to the user. Never inject input, bypass the launcher, raise privileges to force input or weaken security settings.
5. Verify the fresh log names the expected build, profile or safe mode and mod status. A menu alone does not establish that the proxy loaded. For an overlay check default visibility, toggle twice, resize and restore. For picking use a disposable battle, check center and edge selections, then exit without saving.
6. Close normally, restore the test environment from the inventory, and verify original files and settings. Preserve only redacted evidence. Report the last confirmed stage, observed behavior and any unverified steps. A blocked launcher is an incomplete playtest.

## Manual handoff

“Open the intended test installation through your usual launcher and click Play once. Tell me when the game menu appears, or quote the visible error. If the menu opens, try the requested feature and exit normally. Share only the new profile and mod lines from coke.log.”

See the [script reference](../coke-scripts/SKILL.md) for scripts/deploy.ps1 -Preview, including working directories, parameters, effects and checks.
