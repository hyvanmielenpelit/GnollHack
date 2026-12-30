# Steam Workarounds

- Component: Steam client, Steam Input
- Upstream: https://github.com/ValveSoftware/steam-for-linux
- ID prefix: WA-STEAM

Entries follow the schema in [README.md](README.md). Append workarounds before the
`<!-- known-issues -->` line if there is one, otherwise at the end of the file, and known
issues at the end of the file. Never renumber or reuse an ID.

<!-- entries -->

## WA-STEAM-0001: Steam Input's virtual gamepad has no back grips, so the grips reach the game as F2-F5

- Status: active
- Added: 2026-10-28
- GnollHack version: 3.32 (432)
- Component: Steam client, Steam Input
- Package: Steam client
- Defective version: Steam client 1792618285 (SteamOS 3.9.5 stable)
- Platforms: Linux
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-10-31
- Code: `win/win32/xpl/GnollHackX/GnollHackX/Gamepad/GHGamepadKeyMap.cs` (`GHGamepadKeyMap.Primary`); `win/win32/xpl/GnollHackM/Platforms/Avalonia/GHAvaloniaGamepad.cs` (`GHAvaloniaGamepad.TryHandleKey`)
- Remove when: Steam Input can send the back grips to the game as gamepad buttons (a virtual pad with paddle outputs, or a Steam Input API backend in GnollHack), and Verify removal passes.

**Symptom.** A game that reads Steam Input's virtual gamepad cannot see the Steam Deck's
back grips L4, L5, R4 and R5. Bound to anything other than a key, they never reach the game.

**Cause.** The virtual pad ("Microsoft X-Box 360 pad", `28DE:11FF`) is an Xbox 360 device
with 11 buttons, and Steam Input offers no paddle output for it. The keys F13-F24, which no
real keyboard has, cannot be bound in Steam Input, so a layout can only send keys that also
exist on keyboards. A missing feature, not a defect.

**Workaround.** GnollHack's Steam Input layout binds the grips to F2, F3, F4 and F5, which
GnollHack ignores unless the player binds them on the Key Bindings screen; on the Deck the
grip bridge takes them before key bindings do while the bridge is active, and the screen
shows them as reserved then (`GHGamepadKeyMap.BridgeActive`). `GHGamepadKeyMap.Primary`
maps the four keys back to the grips, and `GHAvaloniaGamepad.TryHandleKey` passes them to
the back-grip key bridge, an auxiliary controller that delivers them as grip buttons of the
active pad and marks the keys handled.
See `DEVEL/guides/gamepad_controls.md`.

**Verify removal.** If Steam Input gains paddle outputs on the virtual pad, or GnollHack
gets a Steam Input API backend:
- Rebind the grips in the GnollHack layout to the paddles instead of F2-F5.
- On the Deck, run with `GNOLLHACK_GAMEPAD_LOG=raw` and find the paddle codes in the raw
  event dump.
- Map them in `GHEvdevLayout`, and delete the four entries of `GHGamepadKeyMap.Primary`
  together with the key bridge.
- Build and deploy the Linux flavor. Each grip must act once per press, coming from the evdev
  backend only, with no F2-F5 key events in the `GNOLLHACK_KEY_LOG=1` key log.

Checks:
- 2026-10-28 | Steam client 1792618285, SteamOS 3.9.5 | still-needed | Grips reach the game only as keys (Step 1b G3); no upstream issue found.
- 2026-10-31 | Steam client 1792618285, SteamOS 3.9.5 | still-needed | Same Steam version as the last check; no paddle output added. The live Steam build has the key bridge; the layout that carries this workaround is not yet published.

## WA-STEAM-0002: SteamOS Gaming Mode has no FileChooser portal, and its GTK dialogs take no controller input

- Status: active
- Added: 2026-10-30
- GnollHack version: 3.32 (432)
- Component: SteamOS, gamescope
- Package: SteamOS
- Defective version: SteamOS 3.9.5 stable
- Platforms: Linux
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-10-30
- Code: `win/win32/xpl/GnollHackX/GnollHackX/FileDialog/GHFileDialogHost.cs` (`GHFileDialogHost.UseCustomDialog`)
- Remove when: Gaming Mode offers a file dialog that can be used with a controller, including its overwrite prompt, and Verify removal passes.

**Symptom.** In Gaming Mode, a file dialog opened by the game can only be operated by touch
or the trackpad. The controller does nothing in it or in its "replace this file?" prompt.

**Cause.** Under gamescope, `xdg-desktop-portal` has no `org.freedesktop.portal.FileChooser`
backend, so Avalonia's storage provider falls back to GTK. GTK reads no gamepad, and Steam
Input gives the game a virtual pad rather than keys. A missing feature, not a defect.

**Workaround.** `FileDialogView`, drawn inside the page, replaces the system's dialog for
attaching, importing, sharing and saving downloads whenever
`GHFileDialogHost.UseCustomDialog` is true, including outside Gaming Mode when the last input
came from a controller. See `DEVEL/guides/gamepad_controls.md`.

**Verify removal.** Set `GNOLLHACK_FILE_DIALOG=system` in `~/gnollhack-dev/dev.env` on a
Deck, run in Gaming Mode, and share a file twice to the same name with the controller. The
workaround is still needed if any part of that cannot be done with the controller. Removing
only the Gaming Mode condition keeps the control for controller use on other desktops.

Checks:
- 2026-10-30 | SteamOS 3.9.5 stable | still-needed | The Deck's logs show no FileChooser interface in Gaming Mode; a GTK replace prompt appeared there and could not be operated with the controller.

## WA-STEAM-0003: Steam's overlay draws only on a window swap chain's Present

- Status: active
- Added: 2026-11-06
- GnollHack version: 3.39 (439)
- Component: Steam client, Steam overlay
- Package: Steam client, Avalonia
- Defective version: Steam client 1792618285, Avalonia 12.1.4
- Platforms: Windows (Avalonia)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-11-06
- Code: `win/win32/xpl/GnollHackM/Platforms/Avalonia/AvaloniaDesktopProgram.cs` (`AvaloniaDesktopProgram.CreateDefaultWinComposition`); `win/win32/xpl/GnollHackM/Platforms/Avalonia/GHAvaloniaFrameLoop.cs` (`GHAvaloniaFrameLoop.MaybePulseKeepAlive`)
- Remove when: Avalonia's composition modes give Steam a swap chain it can hook and Steam draws its overlay without new frames from the game, or GnollHack gains a Steamworks overlay callback that can drive the keep-alive, and Verify removal passes.

**Symptom.** On the Avalonia Windows flavor, Steam's overlay (Shift+Tab, notifications)
does not appear. With Avalonia's default composition it never draws, although Steam has
injected it. With a swap chain it draws on the map, but never on MainPage.

**Cause.** Steam's Windows overlay, `GameOverlayRenderer64.dll`, draws when the game's
window swap chain presents a frame. Avalonia's default on Windows composes through WinUI
composition, where the overlay finds nothing to draw on. Avalonia also presents only when
something on the page changed, so a page that is not animating, such as MainPage between
`ImageCarousel` cross-fades, presents nothing for the overlay to draw on. A limitation of
how the two fit together, as far as is known, rather than a defect in either.

**Workaround.** The Windows composition default is `LowLatencyDxgiSwapChain`, an HWND
flip-model swap chain, falling back to WinUI composition and then the redirection surface
(`AvaloniaDesktopProgram.CreateDefaultWinComposition`); `--win-composition=avalonia` restores
Avalonia's own defaults. While `GameOverlayRenderer64.dll` is in the process, the frame loop
pulses a 1 x 1 control in the window's overlay layer whenever nothing has rendered for 33 ms
(`GHAvaloniaFrameLoop.MaybePulseKeepAlive`), so that Avalonia presents about 30 frames a
second on still pages. The pulse is not counted as a submitted frame, and does not run while
the window is minimized or the app is suspended.

**Verify removal.** With a newer Avalonia or Steam client, start the game from Steam:
- With `--win-composition=avalonia`, press Shift+Tab on the map. If the overlay opens and
  responds, the composition default can go.
- Remove the keep-alive's tagged site, build, and start the game from Steam. On MainPage,
  wait between carousel cross-fades and press Shift+Tab. If the overlay opens, redraws and
  closes normally, the keep-alive can go.

Checks:
- 2026-11-06 | Steam client 1792618285, Avalonia 12.1.4 | still-needed | Round A spike, Debug build: with `--win-composition=dxgi` (`LowLatencyDxgiSwapChain`) the overlay works on the map, at a steady 37 FPS.
- 2026-11-06 | Steam client 1792618285, Avalonia 12.1.4 | still-needed | Round A spike: with Avalonia's default (`WinUIComposition`), `GameOverlayRenderer64.dll` is loaded but the overlay never draws.
- 2026-11-06 | Steam client 1792618285, Avalonia 12.1.4 | still-needed | Round A spike: in every mode the overlay never appears on MainPage, which presents nothing between `ImageCarousel` cross-fades.

## WA-STEAM-0004: Steam's keyboard confirms on a press that reaches the game after the keyboard closes

- Status: active
- Added: 2026-12-20
- GnollHack version: 3.63 (463)
- Component: Steam client, Steam Input
- Package: Steam client
- Defective version: Steam client 1792618285 (SteamOS 3.9.5 stable)
- Platforms: Linux
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-12-20
- Code: `win/win32/xpl/GnollHackX/GnollHackX/Gamepad/GHScreenKeyboard.cs` (`GHScreenKeyboard.ClosedTicks`); `win/win32/xpl/GnollHackX/GnollHackX/Gamepad/GHGamepadService.cs` (`GHGamepadService.IsScreenKeyboardHold`); `win/win32/xpl/GnollHackM/Platforms/Avalonia/GHAvaloniaSteamKeyboard.cs` (`GHAvaloniaSteamKeyboard.Register`)
- Remove when: Steam's keyboard withholds a button it consumed from the virtual pad until that button is released, and Verify removal passes.

**Symptom.** In Gaming Mode, confirming a text prompt with R2 on Steam's keyboard answers the
prompt, and then the game runs R2's command, Fire by default. Any button that types on the
keyboard and is still held when it closes reaches the game the same way.

**Cause.** Steam's keyboard consumes the press that types Enter, but the game's virtual pad
(`28DE:11FF`) then reports the button held, and GnollHack sees a new press after the prompt has
closed. Whether Steam returns the pad with the button held, or its Enter fires at a lighter
trigger pull than GnollHack's threshold, is unverified. The press arrived 31 ms after the
keyboard closed, which fits either.

**Workaround.** `GHScreenKeyboard` records when a keyboard it opened closes. For
`GHScreenKeyboard.GamepadHoldSeconds` after that, `GHGamepadService` holds every button that goes
down silent until it is released, and logs `GAMEPAD screen keyboard hold:` with the delay. Only
`GHAvaloniaSteamKeyboard.Register` sets the hold, to half a second.

**Verify removal.** Remove the assignment in `GHAvaloniaSteamKeyboard.Register`, package and deploy
to the Deck. In Gaming Mode, engrave in the dust with fingers, type a word on Steam's keyboard and
confirm with R2, holding it for about a second. The workaround is still needed if the game then
asks what to fire, or fires.

Checks:
- 2026-12-20 | Steam client 1792618285, SteamOS 3.9.5 | still-needed | Reproduced by the user on the Deck before the fix: R2 on Steam's keyboard confirmed a getline and then fired.
- 2026-12-20 | Steam client 1792618285, SteamOS 3.9.5 | still-needed | Deck checks M1-M2 passed with 3.63.463 in Gaming Mode: the hold caught RT 31 ms after the keyboard closed, nothing fired, and the next R2 fired normally.
