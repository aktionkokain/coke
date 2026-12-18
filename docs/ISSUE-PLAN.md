# Coke issue plan

Open issues reviewed in [aktionkokain/coke](https://github.com/aktionkokain/coke/issues). Check off the game tests on a supported build before closing tickets.

## [#12 Multiplayer protection](https://github.com/aktionkokain/coke/issues/12)

Highest priority. Until protection is verified, use a clean game installation for PvP. Identify how each build signals host, join, and other multiplayer transitions before gameplay. Use recorded offline fixtures to test these signals. Gate both built-in overlays and native mods before activation. Arbitrary DLLs may already have installed hooks, so block entry with a clear restart instruction if mods are active. Never rely on unloading a live DLL. Verify host, join, reconnect, unknown builds, and ordinary single-player startup with consenting testers. A local guard cannot enforce checksums on peers.

## [#1 Framed window limits](https://github.com/aktionkokain/coke/issues/1)

Implemented initial sizing and WM_GETMINMAXINFO tracking limits. Set min_window_width and min_window_height under [display] to 1024 and 768 as a starting point for fixed panels. Set max_window_width and max_window_height independently. Each value accepts 0 through 32767 client pixels, with 0 disabling that bound. The minimum wins conflicts. Windows can impose additional tracking limits. Restart after editing.

Unit tests exercise parsing and clamping. Check edge drags, corners, maximize, F11 and restore at 100% and 150% scaling. Confirm the battle bar and dialogs fit at the chosen minimum. These settings do not reflow fixed widgets or constrain borderless fullscreen.

## [#8 Configuration](https://github.com/aktionkokain/coke/issues/8)

Both templates separate rendering, hooks, and LOS controls. Existing values and legacy keys remain valid. The Rust reader treats section names as headings except for [state], which it skips. Keep runtime state intact when editing. Test an existing file with comments, aliases, a profile path and saved update consent through an editor round trip. Compare resolved settings before and after a single change.

## [#9 Camera drift](https://github.com/aktionkokain/coke/issues/9)

Record a map, location, unit lock and X/Z sequence. Compare stock, proxy alone and CokeCamera. Trace input ownership in src/window.rs and camera deltas in mods/coke-camera/src/lib.rs around key release, lock changes and focus loss. If a stale delta persists, clear it at the transition that retained it. Verify no movement with idle input and normal movement after unlock.

## [#10 Missing tiles](https://github.com/aktionkokain/coke/issues/10)

Replay the same camera path using stock controls and the mod. Capture the first incomplete frame and the next frame after WASD or Q/E. Compare camera transforms, terrain visibility refresh and viewport bounds. If only native movement refreshes visibility, route movement through the supported refresh path. Verify complete tiles while panning and after stopping without extra keystrokes.

## [#11 Range difficulty](https://github.com/aktionkokain/coke/issues/11)

Agree on a capability table for each game difficulty. Reserve exact measurements for Basic Training. Read difficulty from a verified game signal, default unknown difficulty to restricted, and share the decision across src/range.rs and mods/coke-range/src/lib.rs. Test numeric readouts, terrain paint, hotkeys and scenario changes at every level. Confirm no stale high-precision overlay remains after changing difficulty.
