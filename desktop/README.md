# Coke for Windows

Run CokeSetup.exe, check one or more detected games and review the profiles before installing. Select a row to change its profile independently. The Coke and Profile columns show files already on disk. Checkboxes select installation targets. Unchecked games stay unchanged. Browse adds a missing executable. Each game is backed up and updated separately. The wizard gets profiles from the [mods release](https://github.com/aktionkokain/Combat-Mission-Mods/releases/latest). For local development place a built Combat-Mission-Mods checkout beside the Coke checkout.

Run CokeManager.exe and select an installation. Filters control which entries appear. The executable determines where changes go. Checked entries are active. Tick or untick entries, then choose **Review changes**. A disabled native mod keeps its files. An archived content pack leaves the active game directory. **Replace DLL** backs up a different binary before writing the catalog copy. **Refresh GitHub** reloads the catalog and compares versions.

**Open local library** expects a folder with core and optionally assets. **Verify app download** checks a companion archive. **Install app from ZIP** imports a local copy. Only use trusted files. REDUX needs manual setup. AIO links to source. **Safe start once** requests a diagnostic launch for the current process tree. Verify the mode in coke.log if a launcher intervenes.

## Building

From this directory run ./build.ps1 -Test and then ./build.ps1 in PowerShell with the .NET Framework compiler installed. Both executables include the proxy and default configuration. The executable name chooses the entry point. Keep the filenames intact.
