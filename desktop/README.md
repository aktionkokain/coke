# Coke desktop

On Windows with .NET Framework 4.8 and PowerShell 7, run ./build.ps1 -Test then ./build.ps1 from this folder. The default input is ../dist. Use -Dist for a different verified release folder. Keep both executable names unchanged. They share the same program and select their entry point by filename.

## Player workflow

1. Open CokeSetup.exe for native mods. Choose a game and profile. Setup installs the proxy and updates the profile setting, preserving other settings. Manual selection can lead to safe mode. Check coke.log after startup. Companion apps need no proxy.
2. Open CokeManager.exe. Scan games reports its result in the status bar. Select a game before queuing changes. Refresh GitHub checks the latest release against SHA256SUMS.txt. Offline startup uses the embedded snapshot. Changing games or catalogs clears the queue.
3. Filter, inspect Metadata and Contents, check rows and choose Review changes. For a different enabled DLL, right-click to disable instead of replacing it. DLL updates retain consent. A different hash alone gives no version ordering.
4. For CMBS Roguelike choose Black Sea, run Check ZIP if desired, check the row, review and apply, then Launch app. Run Black Sea 2.17 once first. Import ZIP accepts an existing publisher archive. Companion files live in %LOCALAPPDATA%\Coke\Apps\<id>. Archive retains the folder with a backup suffix. Restore it manually with the app closed. Native changes and companion changes commit separately.
5. The manager backs up replaced game files beside their originals. To revert, close the game, remove newly added files and restore the corresponding .bak files. Keep saves and companion data separate from cleanup.

## Publish a catalog entry

Submit catalog/<id>/mod.json by PR. Use schema 1 with a unique lowercase ID, name, author, description, category, version, kind, games, repository and entry. Settings is an optional INI basename. Thumbnail is reserved for a future image renderer. An empty games list means no title filter. It makes no compatibility claim.

- native uses a packaged <id>.dll and optional settings. Register the source in scripts/mods.ps1. Missing DLLs are source-only. The manager never imports ZIP consent markers.
- companion uses a GitHub owner/repository with one ZIP in the latest release. Entry is its unique launcher basename. Only the subtree beside that launcher is installed. No post-install scripts. Use Import ZIP for ambiguous releases.
- Arbitrary game-directory overlays, dependency solving, signed catalogs, automatic migrations and independent version ordering are outside this version.

Review source, redistribution rights, supported titles and archive contents before merging. The Windows tag workflow builds catalog.json and both executables after package.ps1. It hashes the release files, then publishes them together. Old releases without a catalog use embedded metadata. A digest checks integrity against the publisher. A future latest release can change after review. Pin reviewed asset digests before treating third-party versions as approved.

## Agent references

See ../.agents/skills/coke-contributor/SKILL.md for the code graph. Bundled MIT guides come from [Apollo](https://github.com/apollographql/skills/tree/main/skills/rust-best-practices) and [Seth Hobson](https://github.com/wshobson/agents/tree/main/plugins/systems-programming/skills/rust-async-patterns). Each guide includes its upstream license.
