# Avalonia Workarounds

- Component: Avalonia, Avalonia.Controls.Maui, Avalonia web view adapters
- Upstream: https://github.com/AvaloniaUI/Avalonia
- ID prefix: WA-AVALONIA

Entries follow the schema in [README.md](README.md). Append workarounds before the
`<!-- known-issues -->` line if there is one, otherwise at the end of the file, and known
issues at the end of the file. Never renumber or reuse an ID.

<!-- entries -->

## WA-AVALONIA-0001: ACM applies MAUI margins twice

- Status: removed
- Added: 2026-10-18 (from git history)
- GnollHack version: 3.28 (428)
- Component: Avalonia.Controls.Maui
- Package: Avalonia.Controls.Maui
- Defective version: Avalonia.Controls.Maui 11.0.0-rc.2.26287.618
- Platforms: Linux, macOS, Windows (Avalonia)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: released
- Fixed upstream in: https://github.com/AvaloniaUI/Avalonia.Controls.Maui/pull/247 (contained in 11.0.0-rc.3.26301.1434)
- Last checked: 2026-11-06
- Code: `win/win32/xpl/GnollHackM/Platforms/Avalonia/GHAvaloniaMargin.cs` (`GHAvaloniaMargin.Register`)
- Remove when: An Avalonia.Controls.Maui release no longer copies the MAUI margin to the Avalonia control, and Verify removal passes.
- Removed: 2026-11-06, 3.39 (439)

**Symptom.** A view with a horizontal margin is measured too narrow: its text wraps, or
the view vanishes when the margin grows with the window.

**Cause.** MAUI already subtracts the margin from the constraints and arranges the view
inside it. ACM also copies the margin to the Avalonia control, whose `Measure` subtracts
it a second time.

**Workaround.** The `Margin` entry of ACM's view mapper is replaced with one that keeps
the Avalonia container and platform view at a zero margin.

**Verify removal.** Remove the `GHAvaloniaMargin.Register` call from `MauiProgram`. Build
the Avalonia flavor, open pages whose labels have horizontal margins and resize the window;
text must not wrap early or disappear.

Checks:
- 2026-10-23 | Avalonia.Controls.Maui 11.0.0-rc.2.26287.618 | unverified | No upstream issue found.
- 2026-11-05 | Avalonia.Controls.Maui 11.0.0-rc.2.26287.618 | unverified | The macOS flavor of the Avalonia port runs this code too; not reproduced on macOS.
- 2026-11-06 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | unverified | Fixed by PR 247: ViewHandler<TVirtualView, TPlatformView> inflates the measure and arrange constraints by the control's margin, so Avalonia removes it only once; ACM still copies the margin to the control. Source read, not a run.
- 2026-11-06 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | removed | Removed with ACM PR 247's fix; Verify removal is runbook check M1, pending.
- 2026-11-06 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | not-needed | Verify removal passed: runbook check M1 on Avalonia Windows, reported by the user.

## WA-AVALONIA-0002: ACM Skia handler mappers chain to MAUI's inert view mappers

- Status: removed
- Added: 2026-10-18 (from git history)
- GnollHack version: 3.28 (428)
- Component: Avalonia.Controls.Maui
- Package: Avalonia.Controls.Maui.SkiaSharp.Views, Avalonia.Controls.Maui
- Defective version: Avalonia.Controls.Maui.SkiaSharp.Views 11.0.0-rc.2.26287.618
- Platforms: Linux, macOS, Windows (Avalonia)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: released
- Fixed upstream in: https://github.com/AvaloniaUI/Avalonia.Controls.Maui/pull/247 (contained in 11.0.0-rc.3.26301.1434)
- Last checked: 2026-11-06
- Code: `win/win32/xpl/GnollHackM/Platforms/Avalonia/Rendering/GHAvaloniaCanvasViewHandler.cs` (`GHAvaloniaCanvasViewHandler.GHMapper`); `win/win32/xpl/GnollHackM/Platforms/Avalonia/Rendering/GHAvaloniaGLViewHandler.cs` (`GHAvaloniaGLViewHandler.GHMapper`); `win/win32/xpl/GnollHackM/Platforms/Linux/Cef/GHCefWebViewHandler.cs` (`GHCefWebViewHandler.Mapper`)
- Remove when: ACM's SKCanvasViewHandler and SKGLViewHandler mappers chain to ACM's own view mappers in a release GnollHack uses, and Verify removal passes.
- Related: WA-AVALONIA-0003
- Removed: 2026-11-06, 3.39 (439)

**Symptom.** Sizes, margins, visibility and the other view properties never reach a Skia
view's Avalonia control.

**Cause.** ACM's `SKCanvasViewHandler` and `SKGLViewHandler` mappers chain to MAUI's own
`ViewHandler` mappers, whose entries do nothing on Avalonia.

**Workaround.** GnollHack's Skia handlers, and its CEF web view handler, build their
mappers on ACM's `ViewHandler.ViewMapper` and `ViewCommandMapper` and list the Skia
entries they need explicitly.

**Verify removal.** Chain the two Skia handlers' mappers to ACM's own handler mappers.
Build the Avalonia flavor and check that the game map, the menus and CustomLabel views
size, hide and show as on WinUI.

Checks:
- 2026-10-23 | Avalonia.Controls.Maui.SkiaSharp.Views 11.0.0-rc.2.26287.618 | unverified | No upstream issue found.
- 2026-11-05 | Avalonia.Controls.Maui.SkiaSharp.Views 11.0.0-rc.2.26287.618 | unverified | The macOS flavor of the Avalonia port runs this code too; not reproduced on macOS.
- 2026-11-06 | Avalonia.Controls.Maui.SkiaSharp.Views 11.0.0-rc.3.26301.1434 | unverified | Fixed by PR 247: the SKCanvasViewHandler and SKGLViewHandler mappers chain to ACM's ViewHandler.ViewMapper and ViewCommandMapper. Source read, not a run.
- 2026-11-06 | Avalonia.Controls.Maui.SkiaSharp.Views 11.0.0-rc.3.26301.1434 | removed | Removed with ACM PR 247's fix; Verify removal is runbook check M3, pending.
- 2026-11-06 | Avalonia.Controls.Maui.SkiaSharp.Views 11.0.0-rc.3.26301.1434 | not-needed | Verify removal passed: runbook check M3 on Avalonia Windows, reported by the user.

## WA-AVALONIA-0003: Aligned Skia views collapse to zero size

- Status: active
- Added: 2026-10-18 (from git history)
- GnollHack version: 3.28 (428)
- Component: Avalonia.Controls.Maui
- Package: Avalonia.Controls.Maui.SkiaSharp.Views
- Defective version: Avalonia.Controls.Maui.SkiaSharp.Views 11.0.0-rc.2.26287.618
- Platforms: Linux, macOS, Windows (Avalonia)
- Upstream issue: https://github.com/AvaloniaUI/Avalonia.Controls.Maui/issues/201
- Upstream status when added: released
- Upstream status: released
- Fixed upstream in: https://github.com/AvaloniaUI/Avalonia.Controls.Maui/pull/230 (contained in 11.0.0-rc.2.26287.618)
- Last checked: 2026-11-06
- Code: `win/win32/xpl/GnollHackM/Platforms/Avalonia/Rendering/GHAvaloniaCanvasViewHandler.cs` (`GHAvaloniaCanvasViewHandler.MapLayoutAlignment`); `win/win32/xpl/GnollHackM/Platforms/Avalonia/Rendering/GHAvaloniaGLViewHandler.cs` (`GHAvaloniaGLViewHandler.MapLayoutAlignment`)
- Remove when: ACM stops mapping MAUI layout options onto the alignment of Skia controls, or GnollHack's Skia controls stop measuring zero, and Verify removal passes.
- Related: WA-AVALONIA-0002

**Symptom.** A Skia view with a Start, Center or End option has zero width or height and
draws nothing.

**Cause.** ACM maps the MAUI layout options onto the Avalonia control's alignment,
although MAUI has already aligned the frame it arranges the control in. An aligned Avalonia
control takes its own desired size, which is zero for a view that MAUI sizes itself.
PR 230 fixed this inside ACM's `SKCanvasViewControl.MeasureOverride`, which now returns
the available size, while `ViewHandler` still maps the alignment. GnollHack's
`GHAvaloniaCanvasControl` and `GHAvaloniaGLControl` override `MeasureOverride` to return
zero, so the fix does not reach them.

**Workaround.** The horizontal and vertical alignment mapper entries of both Skia handlers
are no-ops, so the control stays stretched over MAUI's frame.

**Verify removal.** Remove the two `MapLayoutAlignment` entries. Build the Avalonia
flavor and check that Skia views with Start, Center or End options keep their size. GnollHack's controls override `MeasureOverride` to return zero, so ACM's fix in PR
230 may not reach them.

Checks:
- 2026-10-23 | Avalonia.Controls.Maui.SkiaSharp.Views 11.0.0-rc.2.26287.618 | unverified | Issue closed as completed by PR 230, which the shipped version contains; not re-tested with GnollHack's MeasureOverride.
- 2026-10-23 | Avalonia.Controls.Maui.SkiaSharp.Views 11.0.0-rc.2.26287.618 | still-needed | ACM's ViewHandler still maps layout alignment; PR 230's fix is in SKCanvasViewControl.MeasureOverride, which GHAvaloniaCanvasControl and GHAvaloniaGLControl override to return zero. Decompiled shipped package, not a run.
- 2026-11-05 | Avalonia.Controls.Maui.SkiaSharp.Views 11.0.0-rc.2.26287.618 | unverified | The macOS flavor of the Avalonia port runs this code too; not reproduced on macOS.
- 2026-11-06 | Avalonia.Controls.Maui.SkiaSharp.Views 11.0.0-rc.3.26301.1434 | still-needed | PR 247 chains the Skia handler mappers to ACM's ViewMapper, which still maps layout alignment, and GHAvaloniaCanvasControl and GHAvaloniaGLControl still measure zero. Source read, not a run.

## WA-AVALONIA-0004: ACM ViewHandler.GetDesiredSize is not virtual

- Status: removed
- Added: 2026-10-18 (from git history)
- GnollHack version: 3.28 (428)
- Component: Avalonia.Controls.Maui
- Package: Avalonia.Controls.Maui
- Defective version: Avalonia.Controls.Maui 11.0.0-rc.2.26287.618
- Platforms: Linux, macOS, Windows (Avalonia)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: released
- Fixed upstream in: https://github.com/AvaloniaUI/Avalonia.Controls.Maui/pull/247 (contained in 11.0.0-rc.3.26301.1434)
- Last checked: 2026-11-06
- Code: `win/win32/xpl/GnollHackX/GnollHackX/CustomLabel.cs` (`AutoSizeSKCanvasViewHandler`)
- Remove when: ACM's `GetDesiredSize` can be overridden in a release GnollHack uses, and Verify removal passes.
- Removed: 2026-11-06, 3.39 (439)

**Symptom.** CustomLabel cannot report its own measured size through its handler.

**Cause.** ACM's `ViewHandler.GetDesiredSize` is not virtual, unlike MAUI's.

**Workaround.** The Avalonia `AutoSizeSKCanvasViewHandler` re-implements `IViewHandler`
and hides `GetDesiredSize` with `new`, so MAUI's interface call reaches CustomLabel's
measurement.

**Verify removal.** Replace the `new` method with an override, as in the non-Avalonia
handler. Build the Avalonia flavor and check that auto-sized labels (popups, menu
headers) have the same size as on WinUI.

Checks:
- 2026-10-23 | Avalonia.Controls.Maui 11.0.0-rc.2.26287.618 | unverified | No upstream issue found.
- 2026-11-05 | Avalonia.Controls.Maui 11.0.0-rc.2.26287.618 | unverified | The macOS flavor of the Avalonia port runs this code too; not reproduced on macOS.
- 2026-11-06 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | unverified | Fixed by PR 247: ViewHandler<TVirtualView, TPlatformView>.GetDesiredSize is virtual. Source read, not a run.
- 2026-11-06 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | removed | Removed with ACM PR 247's fix; Verify removal is runbook check M3, pending.
- 2026-11-06 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | not-needed | Verify removal passed: runbook check M3 on Avalonia Windows, reported by the user.

## WA-AVALONIA-0005: ACM does not apply InputTransparent to layouts

- Status: removed
- Added: 2026-10-18 (from git history)
- GnollHack version: 3.28 (428)
- Component: Avalonia.Controls.Maui
- Package: Avalonia.Controls.Maui
- Defective version: Avalonia.Controls.Maui 11.0.0-rc.2.26287.618
- Platforms: Linux, macOS, Windows (Avalonia)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: released
- Fixed upstream in: https://github.com/AvaloniaUI/Avalonia.Controls.Maui/pull/247 (contained in 11.0.0-rc.3.26301.1434)
- Last checked: 2026-11-06
- Code: `win/win32/xpl/GnollHackM/Platforms/Avalonia/GHAvaloniaLayoutInput.cs` (`GHAvaloniaLayoutInput.Register`)
- Remove when: ACM's layout handler honors `InputTransparent` and `CascadeInputTransparent` in a release GnollHack uses, and Verify removal passes.
- Removed: 2026-11-06, 3.39 (439)

**Symptom.** An input-transparent layout still catches pointer input, so the controls
under it cannot be clicked.

**Cause.** ACM's layout handler does not map `InputTransparent` to the Avalonia panel. An
Avalonia panel with any background brush, even a transparent one, is hit-testable.

**Workaround.** Appended `InputTransparent` and `Background` mappings turn hit testing
off for a cascading input-transparent layout, and clear the background of a
non-cascading one.

**Verify removal.** Remove the `GHAvaloniaLayoutInput.Register` call. Build the Avalonia
flavor and check that input-transparent layouts let clicks through to the map and buttons
below them.

Checks:
- 2026-10-23 | Avalonia.Controls.Maui 11.0.0-rc.2.26287.618 | unverified | No upstream issue found.
- 2026-11-05 | Avalonia.Controls.Maui 11.0.0-rc.2.26287.618 | unverified | The macOS flavor of the Avalonia port runs this code too; not reproduced on macOS.
- 2026-11-06 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | unverified | Fixed by PR 247: LayoutHandler maps InputTransparent to its LayoutPanel. ACM does not map CascadeInputTransparent by name; the cascading case is not checked. Source read, not a run.
- 2026-11-06 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | removed | Removed with ACM PR 247's fix; Verify removal is runbook check M3, pending.
- 2026-11-06 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | not-needed | Verify removal passed: runbook check M3 on Avalonia Windows, reported by the user.

## WA-AVALONIA-0006: Scroll view content keeps its first alignment

- Status: removed
- Added: 2026-10-19 (from git history)
- GnollHack version: 3.28 (428)
- Component: Avalonia.Controls.Maui
- Package: Avalonia.Controls.Maui
- Defective version: Avalonia.Controls.Maui 11.0.0-rc.2.26287.618
- Platforms: Linux, macOS, Windows (Avalonia)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: released
- Fixed upstream in: https://github.com/AvaloniaUI/Avalonia.Controls.Maui/pull/247 (contained in 11.0.0-rc.3.26301.1434)
- Last checked: 2026-11-06
- Code: `win/win32/xpl/GnollHackM/Platforms/Avalonia/GHAvaloniaAlignment.cs` (`GHAvaloniaAlignment.MapScrollContent`)
- Remove when: ACM updates a scroll view content's alignment when its layout options change, in a release GnollHack uses, and Verify removal passes.
- Removed: 2026-11-06, 3.39 (439)

**Symptom.** Content of a scroll view whose layout options change after it is shown
(VaultPage) keeps its original alignment.

**Cause.** ACM sets the Avalonia alignment of a scroll view's content from the MAUI
options only when the handler is created, and MAUI does not remap them on change.

**Workaround.** The content's `VerticalOptions` and `HorizontalOptions` changes are
watched, and the matching alignment mapper entry is run again.

**Verify removal.** Remove the `MapScrollContent` mapping. Build the Avalonia flavor, open
VaultPage and change what it shows; the content must be aligned as on WinUI.

Checks:
- 2026-10-23 | Avalonia.Controls.Maui 11.0.0-rc.2.26287.618 | unverified | No upstream issue found.
- 2026-11-05 | Avalonia.Controls.Maui 11.0.0-rc.2.26287.618 | unverified | The macOS flavor of the Avalonia port runs this code too; not reproduced on macOS.
- 2026-11-06 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | unverified | Fixed by PR 247: ViewHandler maps the layout alignment again when HorizontalOptions or VerticalOptions change. Source read, not a run.
- 2026-11-06 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | removed | Removed with ACM PR 247's fix; Verify removal is runbook check M2, pending.
- 2026-11-06 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | not-needed | Verify removal passed: runbook check M2 on Avalonia Windows, reported by the user.

## WA-AVALONIA-0007: Check box sits above the center of its label

- Status: removed
- Added: 2026-10-19 (from git history)
- GnollHack version: 3.28 (428)
- Component: Avalonia.Controls.Maui
- Package: Avalonia.Controls.Maui
- Defective version: Avalonia.Controls.Maui 11.0.0-rc.2.26287.618
- Platforms: Linux, macOS, Windows (Avalonia)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: released
- Fixed upstream in: https://github.com/AvaloniaUI/Avalonia.Controls.Maui/pull/247 (contained in 11.0.0-rc.3.26301.1434)
- Last checked: 2026-11-06
- Code: `win/win32/xpl/GnollHackM/Platforms/Avalonia/GHAvaloniaAlignment.cs` (`GHAvaloniaAlignment.MapCheckBoxTemplate`)
- Remove when: ACM's check box centers its box vertically in a release GnollHack uses, and Verify removal passes.
- Removed: 2026-11-06, 3.39 (439)

**Symptom.** A check box's box sits above the vertical center of the label next to it.

**Cause.** ACM's check box is MAUI's 44-unit minimum height, while the Fluent template
keeps the box at the top of a `CheckBoxMinHeight`-high area.

**Workaround.** When the template is applied, the box's indicator is centered
vertically.

**Verify removal.** Remove the `MapCheckBoxTemplate` mapping. Build the Avalonia flavor,
open SettingsPage and check that each box lines up with its label.

Checks:
- 2026-10-23 | Avalonia.Controls.Maui 11.0.0-rc.2.26287.618 | unverified | No upstream issue found.
- 2026-11-05 | Avalonia.Controls.Maui 11.0.0-rc.2.26287.618 | unverified | The macOS flavor of the Avalonia port runs this code too; not reproduced on macOS.
- 2026-11-06 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | unverified | Fixed by PR 247: CheckBoxHandler centers the box area vertically. Source read, not a run.
- 2026-11-06 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | removed | Removed with ACM PR 247's fix; Verify removal is runbook check M1, pending.
- 2026-11-06 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | not-needed | Verify removal passed: runbook check M1 on Avalonia Windows, reported by the user.

## WA-AVALONIA-0008: ACM leaves some control colors to the Fluent theme

- Status: active
- Added: 2026-10-19 (from git history)
- GnollHack version: 3.28 (428)
- Component: Avalonia.Controls.Maui
- Package: Avalonia.Controls.Maui
- Defective version: Avalonia.Controls.Maui 11.0.0-rc.2.26287.618
- Platforms: Linux, macOS, Windows (Avalonia)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-11-06
- Code: `win/win32/xpl/GnollHackM/Platforms/Avalonia/GHAvaloniaHandlerMappings.cs` (`GHAvaloniaHandlerMappings.MapButtonDisabledBackground`)
- Remove when: ACM sets `ButtonBackgroundDisabled` from the button's background in a release GnollHack uses, and Verify removal passes.

**Symptom.** A disabled transparent button, such as the one inside every
`CustomImageButton`, is covered by a translucent gray (dark theme) or black (light theme)
layer. It is most visible on the Steam Deck, whose dark theme Avalonia follows, for
example over the main menu's upper buttons when Exit disables them.

**Cause.** ACM sets only the pointer-over and pressed button backgrounds, so the Fluent
`:disabled` style draws `ButtonBackgroundDisabled` (`SystemBaseLowColor`, 20 % white in
the dark theme and 20 % black in the light theme) instead of the button's background.

**Workaround.** An appended mapping sets the `ButtonBackgroundDisabled` resource from the
button's background, as MAUI's WinUI handler shows it.

**Verify removal.** Remove the button mapping in `GHAvaloniaHandlerMappings.Register`. Build the
Avalonia flavor and run it in the dark theme (the Steam Deck, or Windows in dark mode);
disabled buttons, including the main menu's upper buttons after pressing Exit, must look
as on WinUI.

Checks:
- 2026-10-23 | Avalonia.Controls.Maui 11.0.0-rc.2.26287.618 | unverified | No upstream issue found.
- 2026-10-27 | Avalonia.Controls.Maui 11.0.0-rc.2.26287.618 | still-needed | Disabled button background seen on the Steam Deck; ACM's ButtonExtensions sets no ButtonBackgroundDisabled. Background mapping added.
- 2026-11-05 | Avalonia.Controls.Maui 11.0.0-rc.2.26287.618 | unverified | The macOS flavor of the Avalonia port runs this code too; not reproduced on macOS.
- 2026-11-06 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | still-needed | PR 247 sets ButtonForegroundDisabled, the Entry and Editor caret brush and the check box resources, but still no ButtonBackgroundDisabled, so the background mapping stays needed. Source read, not a run.
- 2026-11-06 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | still-needed | Text color, caret and check box mappings removed: ACM sets them since PR 247. ACM still sets no ButtonBackgroundDisabled.

## WA-AVALONIA-0009: ACM Skia controls raise no hover touch actions

- Status: removed
- Added: 2026-10-18 (from git history)
- GnollHack version: 3.28 (428)
- Component: Avalonia.Controls.Maui
- Package: Avalonia.Controls.Maui.SkiaSharp.Views
- Defective version: Avalonia.Controls.Maui.SkiaSharp.Views 11.0.0-rc.2.26287.618
- Platforms: Linux, macOS, Windows (Avalonia)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: released
- Fixed upstream in: https://github.com/AvaloniaUI/Avalonia.Controls.Maui/pull/247 (contained in 11.0.0-rc.3.26301.1434)
- Last checked: 2026-11-06
- Code: `win/win32/xpl/GnollHackM/Platforms/Avalonia/Rendering/GHAvaloniaPointerHover.cs` (`GHAvaloniaPointerHover`); `win/win32/xpl/GnollHackM/Platforms/Avalonia/Rendering/GHAvaloniaCanvasControl.cs` (`GHAvaloniaCanvasControl.OnPointerEntered`); `win/win32/xpl/GnollHackM/Platforms/Avalonia/Rendering/GHAvaloniaGLControl.cs` (`GHAvaloniaGLControl.OnPointerEntered`)
- Remove when: ACM's Skia controls raise Entered, Moved and Exited for a mouse without contact, in a release GnollHack uses, and Verify removal passes.
- Removed: 2026-11-06, 3.39 (439)

**Symptom.** Mouse hover over the map and canvas views does nothing: no hover
highlighting or mouse pointer tracking.

**Cause.** ACM's `SKCanvasViewControl` and `SKGLViewControl` raise touch actions only
while a button is pressed; SkiaSharp's views on WinUI also raise the no-contact Entered,
Moved and Exited actions.

**Workaround.** GnollHack's canvas and GL controls raise those actions for mouse pointers
without contact, with hover moves limited to 120 per second as on WinUI.

**Verify removal.** Remove the pointer overrides from both controls. Build the Avalonia
flavor and check that hovering the mouse over the map still updates the hover display.

Checks:
- 2026-10-23 | Avalonia.Controls.Maui.SkiaSharp.Views 11.0.0-rc.2.26287.618 | unverified | No upstream issue found.
- 2026-11-05 | Avalonia.Controls.Maui.SkiaSharp.Views 11.0.0-rc.2.26287.618 | unverified | The macOS flavor of the Avalonia port runs this code too; not reproduced on macOS.
- 2026-11-06 | Avalonia.Controls.Maui.SkiaSharp.Views 11.0.0-rc.3.26301.1434 | unverified | Fixed by PR 247: SKCanvasViewControl and SKGLViewControl raise Entered, Exited and hover Moved themselves, for every pointer type and without a rate limit. GHAvaloniaCanvasControl and GHAvaloniaGLControl call the base overrides and then raise their own, so on this version each hover action is raised twice until those overrides go. Source read, not a run.
- 2026-11-06 | Avalonia.Controls.Maui.SkiaSharp.Views 11.0.0-rc.3.26301.1434 | removed | Removed with ACM PR 247's fix; Verify removal is runbook checks M3 and M4, pending.
- 2026-11-06 | Avalonia.Controls.Maui.SkiaSharp.Views 11.0.0-rc.3.26301.1434 | not-needed | Verify removal passed: runbook check M3 on Avalonia Windows and M4 on the Steam Deck, reported by the user.

## WA-AVALONIA-0010: ACM canvas view paints inside the render pass

- Status: superseded
- Added: 2026-10-18 (from git history)
- GnollHack version: 3.28 (428)
- Component: Avalonia.Controls.Maui
- Package: Avalonia.Controls.Maui.SkiaSharp.Views
- Defective version: Avalonia.Controls.Maui.SkiaSharp.Views 11.0.0-rc.2.26287.618
- Platforms: Linux, macOS, Windows (Avalonia)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: released
- Fixed upstream in: https://github.com/AvaloniaUI/Avalonia.Controls.Maui/pull/247 (contained in 11.0.0-rc.3.26301.1434)
- Last checked: 2026-11-06
- Code: `win/win32/xpl/GnollHackM/Platforms/Avalonia/Rendering/GHAvaloniaCanvasControl.cs` (`GHAvaloniaCanvasControl`); `win/win32/xpl/GnollHackM/Platforms/Avalonia/Rendering/GHAvaloniaCanvasViewHandler.cs` (`GHAvaloniaCanvasViewHandler.CreatePlatformView`)
- Remove when: ACM's canvas view raises `PaintSurface` where a handler may change MAUI properties, as SkiaSharp's views do on other platforms, and Verify removal passes.
- Related: WA-AVALONIA-0021
- Superseded by: WA-AVALONIA-0021

**Symptom.** GnollHack's raster views cannot paint safely through ACM's canvas control:
they read and write MAUI properties while painting.

**Cause.** ACM's `SKCanvasViewControl` paints as part of Avalonia's render pass, where
changes to the visual tree are not allowed.

**Workaround.** `GHAvaloniaCanvasControl` paints into its own raster surface on the UI
thread, in one coalesced dispatcher operation below layout priority, and `Render` only
draws the last painted image, clipped to the control's bounds because an image painted
before a resize can be larger than them. A request made inside the platform frame callback
paints at once instead, which is also outside the render pass (WA-AVALONIA-0021).

**Verify removal.** Make the canvas handler create ACM's own control. Build the Avalonia
flavor, play a game and open menus, popups and the message window; nothing may throw or
log a paint failure, and every canvas must update.

Checks:
- 2026-10-23 | Avalonia.Controls.Maui.SkiaSharp.Views 11.0.0-rc.2.26287.618 | unverified | No upstream issue found.
- 2026-10-27 | Avalonia.Controls.Maui.SkiaSharp.Views 11.0.0-rc.2.26287.618 | unverified | Requests inside the platform frame callback paint at once, for WA-AVALONIA-0021.
- 2026-11-01 | Avalonia.Controls.Maui.SkiaSharp.Views 11.0.0-rc.2.26287.618 | unverified | `Render` clips the image to the control's bounds; a canvas that shrank left stale pixels outside them.
- 2026-11-05 | Avalonia.Controls.Maui.SkiaSharp.Views 11.0.0-rc.2.26287.618 | unverified | The macOS flavor of the Avalonia port runs this code too; not reproduced on macOS.
- 2026-11-06 | Avalonia.Controls.Maui.SkiaSharp.Views 11.0.0-rc.3.26301.1434 | unverified | PR 247 paints SKCanvasViewControl on the UI thread outside the render pass. GHAvaloniaCanvasControl keeps the base's attach, bounds, visibility and scaling triggers, so on this version the base also paints PaintSurfaceAction into its own bitmap, which GnollHack's Render never draws. The frame-callback paint for WA-AVALONIA-0021 has no ACM equivalent. Source read, not a run.
- 2026-11-06 | Avalonia.Controls.Maui.SkiaSharp.Views 11.0.0-rc.3.26301.1434 | removed | PR 247 paints on the UI thread after layout. GHAvaloniaCanvasControl stays for WA-AVALONIA-0021, which now carries its tags.

## WA-AVALONIA-0011: ACM font registrar misreads UTF-16 font names

- Status: removed
- Added: 2026-10-18 (from git history)
- GnollHack version: 3.28 (428)
- Component: Avalonia.Controls.Maui
- Package: Avalonia.Controls.Maui
- Defective version: Avalonia.Controls.Maui 11.0.0-rc.2.26287.618
- Platforms: Linux, macOS, Windows (Avalonia)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: released
- Fixed upstream in: https://github.com/AvaloniaUI/Avalonia.Controls.Maui/pull/247 (contained in 11.0.0-rc.3.26301.1434)
- Last checked: 2026-11-06
- Code: `win/win32/xpl/GnollHackM/Platforms/Avalonia/GHAvaloniaFontRegistrar.cs` (`GHAvaloniaFontRegistrar`); `win/win32/xpl/GnollHackM/MauiProgram.cs` (`MauiProgram.CreateMauiApp`)
- Remove when: ACM's font registrar decodes Unicode-platform names as UTF-16 in a release GnollHack uses, and Verify removal passes.
- Removed: 2026-11-06, 3.39 (439)

**Symptom.** Fonts whose names are stored for the Unicode platform, such as diablo_h.ttf
and archristy.ttf, do not resolve, and text falls back to another font.

**Cause.** ACM's own name table reader decodes UTF-16 names of the Unicode platform as
UTF-8.

**Workaround.** ACM's `IFontRegistrar` is replaced with `GHAvaloniaFontRegistrar`, which
loads each font into a font collection of its own and resolves it to the family name
Avalonia reads from the font.

**Verify removal.** Remove the `IFontRegistrar` replacement from `CreateMauiApp`. Build
the Avalonia flavor and check that text set in diablo_h.ttf and archristy.ttf shows in
those fonts. GnollHack's registrar also adjusts vertical metrics, which must move
elsewhere first.

Checks:
- 2026-10-23 | Avalonia.Controls.Maui 11.0.0-rc.2.26287.618 | unverified | No upstream issue found.
- 2026-11-05 | Avalonia.Controls.Maui 11.0.0-rc.2.26287.618 | unverified | The macOS flavor of the Avalonia port runs this code too; not reproduced on macOS.
- 2026-11-06 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | unverified | Fixed by PR 247: AvaloniaMauiFontRegistrar reads the family name the way Avalonia's GlyphTypeface does. GnollHack's registrar also adjusts vertical metrics. Source read, not a run.
- 2026-11-06 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | removed | Removed with ACM PR 247's fix. GHAvaloniaFontRegistrar stays for the DirectWrite vertical metrics, which is not a workaround; its tags are gone. Verify removal is runbook check M1, pending.
- 2026-11-06 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | not-needed | Verify removal passed: runbook check M1 on Avalonia Windows, reported by the user.

## WA-AVALONIA-0012: ACM converts MauiFont items after the resource step

- Status: removed
- Added: 2026-10-18 (from git history)
- GnollHack version: 3.28 (428)
- Component: Avalonia.Controls.Maui
- Package: Avalonia.Controls.Maui
- Defective version: Avalonia.Controls.Maui 11.0.0-rc.2.26287.618
- Platforms: Linux, macOS, Windows (Avalonia)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: released
- Fixed upstream in: https://github.com/AvaloniaUI/Avalonia.Controls.Maui/pull/247 (contained in 11.0.0-rc.3.26301.1434)
- Last checked: 2026-11-06
- Code: `win/win32/xpl/GnollHackM/GnollHackM.csproj` (`AvaloniaResource` fonts)
- Remove when: ACM's build converts `MauiFont` items before Avalonia's resource step in a release GnollHack uses, and Verify removal passes.
- Removed: 2026-11-06, 3.39 (439)

**Symptom.** Fonts given as `MauiFont` items are missing from the Avalonia build.

**Cause.** ACM converts `MauiFont` items to Avalonia resources only after the resource step
has run, so the resource blob never reaches the compiler.

**Workaround.** For the Avalonia flavor the fonts are `AvaloniaResource` items from the
start, at `Assets/Fonts/`, the path the font registrar reads.

**Verify removal.** Replace the `AvaloniaResource` font item with `MauiFont` for the
Avalonia flavor. Build it and check that every game font loads (the registrar logs a
failure per font).

Checks:
- 2026-10-23 | Avalonia.Controls.Maui 11.0.0-rc.2.26287.618 | unverified | No upstream issue found.
- 2026-11-05 | Avalonia.Controls.Maui 11.0.0-rc.2.26287.618 | unverified | The macOS flavor of the Avalonia port runs this code too; not reproduced on macOS.
- 2026-11-06 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | unverified | Fixed by PR 247: Avalonia.Controls.Maui.targets converts MauiFont items before Avalonia's resource step. Source read, not a run.
- 2026-11-06 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | removed | Removed with ACM PR 247's fix; Verify removal is runbook check M1, pending.
- 2026-11-06 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | not-needed | Verify removal passed: runbook check M1 on Avalonia Windows, reported by the user.

## WA-AVALONIA-0013: ACM Essentials leaves most Essentials APIs unimplemented

- Status: active
- Added: 2026-10-18 (from git history)
- GnollHack version: 3.28 (428)
- Component: Avalonia.Controls.Maui
- Package: Avalonia.Controls.Maui.Essentials
- Defective version: Avalonia.Controls.Maui.Essentials 11.0.0-rc.2.26287.618
- Platforms: Linux, macOS, Windows (Avalonia)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-11-05
- Code: `win/win32/xpl/GnollHackM/Platforms/Avalonia/Essentials/GHAvaloniaEssentials.cs` (`GHAvaloniaEssentials.InstallEarly`); `win/win32/xpl/GnollHackM/Platforms/Avalonia/Essentials/GHAvaloniaEssentials.cs` (`GHAvaloniaEssentials.InstallAfterBuilder`); `win/win32/xpl/GnollHackM/MauiProgram.cs` (`MauiProgram.CreateMauiApp`); `win/win32/xpl/GnollHackX/GnollHackX/AppUtils.cs` (`AppUtils.CheckAndRequestWritePermission`); `win/win32/xpl/GnollHackX/GnollHackX/AppUtils.cs` (`AppUtils.CheckAndRequestReadPermission`); `win/win32/xpl/GnollHackX/GnollHackX/Pages/MainScreen/ResetPage.xaml.cs` (`ResetPage.CheckAndRequestWritePermission`); `win/win32/xpl/GnollHackX/GnollHackX/Pages/MainScreen/ResetPage.xaml.cs` (`ResetPage.CheckAndRequestReadPermission`)
- Remove when: Avalonia.Controls.Maui.Essentials implements the APIs GnollHack uses in a release GnollHack uses, and Verify removal passes for each one.

**Symptom.** DeviceDisplay, DeviceInfo, Battery, Connectivity, SecureStorage, Browser,
Launcher, Share and Permissions throw `NotImplementedInReferenceAssemblyException`, the
portable MAUI Essentials behavior.

**Cause.** ACM Essentials implements only a few APIs (Preferences, FileSystem, FilePicker,
MediaPicker, HapticFeedback, Screenshot, WebAuthenticator). MAUI's facades have only
internal setters for another implementation.

**Workaround.** GnollHack's own implementations are installed into the facades with
`UnsafeAccessor` before GHApp's static initializers run, and Preferences and AppInfo
again after `UseAvaloniaEssentials` and `UseAvaloniaApp` replace them. ACM's FilePicker is
wrapped by `GHAvaloniaFilePicker` at that point too, for `WA-STEAM-0002`. Storage permission
checks return Granted without calling Permissions.

**Verify removal.** For each API ACM gains, drop GnollHack's installer line for it (or
the `#if GNH_AVALONIA` branch of a permission check). Build the Avalonia flavor, start
it, and use the features that call that API (sharing a file, opening a web link, the reset
page's file commands); nothing may throw.

Checks:
- 2026-10-23 | Avalonia.Controls.Maui.Essentials 11.0.0-rc.2.26287.618 | unverified | No upstream issue found.
- 2026-11-05 | Avalonia.Controls.Maui.Essentials 11.0.0-rc.2.26287.618 | unverified | The macOS flavor of the Avalonia port runs this code too; not reproduced on macOS.

## WA-AVALONIA-0014: Avalonia's render timer keeps a stale RandR rate

- Status: active
- Added: 2026-10-18 (from git history)
- GnollHack version: 3.28 (428)
- Component: Avalonia
- Package: Avalonia
- Defective version: Avalonia 12.1.4 (via Avalonia.Controls.Maui 11.0.0-rc.2.26287.618)
- Platforms: Linux
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackM/Platforms/Avalonia/GHAvaloniaFrameLoop.cs` (`GHAvaloniaFrameLoop.MaybeAdjustRenderTimer`); `win/win32/xpl/GnollHackM/Platforms/Avalonia/GHAvaloniaFrameLoop.cs` (`GHAvaloniaFrameLoop.LookUpRenderTimer`)
- Remove when: Avalonia's render timer follows the display's actual rate, or exposes a public rate setting, in a release GnollHack uses, and Verify removal passes.

**Symptom.** With the GLX swap interval applied, frames arrive below the display's refresh
rate.

**Cause.** Avalonia's `SleepLoopRenderTimer` runs at a rate taken from a stale RandR
value, and its `DesiredFps`, like `AvaloniaLocator` and `IRenderLoop`, is `[PrivateApi]`,
internal in the reference assemblies.

**Workaround.** Once a second while the swap interval is applied, `DesiredFps` is read by
reflection and raised to twice the estimated refresh rate when it is below 1.5 times the
estimate.

**Verify removal.** Make `MaybeAdjustRenderTimer` return at once. Build the Avalonia
flavor for Linux, play on a 120 Hz or faster monitor with debug logging on, and check
that the frame loop report's frame deltas match the monitor's rate.

Checks:
- 2026-10-23 | Avalonia 12.1.4 | unverified | No upstream issue found.

## WA-AVALONIA-0015: Avalonia's Screen reports no refresh rate

- Status: active
- Added: 2026-10-20 (from git history)
- GnollHack version: 3.28 (428)
- Component: Avalonia
- Package: Avalonia
- Defective version: Avalonia 12.1.4 (via Avalonia.Controls.Maui 11.0.0-rc.2.26287.618)
- Platforms: Linux, macOS, Windows (Avalonia)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-11-05
- Code: `win/win32/xpl/GnollHackM/Platforms/Avalonia/GHAvaloniaMonitorRefreshRate.cs` (`GHAvaloniaMonitorRefreshRate`); `win/win32/xpl/GnollHackM/Platforms/Avalonia/Essentials/GHAvaloniaDeviceDisplay.cs` (`GHAvaloniaDeviceDisplay.UpdateMonitorRefreshRate`); `win/win32/xpl/GnollHackM/Platforms/Linux/GHRandr.cs` (`GHRandr`)
- Remove when: Avalonia's `Screen` reports the display mode's refresh rate in a release GnollHack uses, and Verify removal passes.

**Symptom.** DeviceDisplay's refresh rate can only be estimated from frame deltas, and
does not settle on the monitor's exact rate. On Linux the estimate also follows any
irregular frame timing, since it has nothing to snap to.

**Cause.** Avalonia's `Screen` has no refresh rate. Avalonia's X11 backend reads the RandR
rates internally, for its render timer, but does not expose them.

**Workaround.** On Windows the rate of the window's monitor is read with
`MonitorFromWindow`, `GetMonitorInfoW` and `EnumDisplaySettingsW`; on Linux, `GHRandr`
reads the mode of the X11 RandR CRTC under the window's screen on its own display
connection; on macOS, CoreGraphics' display mode of the screen's `CGDirectDisplayID` (from
`Screen.TryGetPlatformHandle`), with CoreVideo's nominal rate when the mode reports none. The
frame loop's estimate snaps to that rate.

**Verify removal.** Replace the user32 and RandR reads with Avalonia's rate. Build the
Avalonia flavor for Windows, move the window between monitors of different rates, and check
that DeviceDisplay reports each monitor's rate. Build the Linux flavor, start it with debug
log messages on, and check that the log shows the monitor rate read from RandR. Do the same
with the macOS flavor on a Mac.

Checks:
- 2026-10-23 | Avalonia 12.1.4 | unverified | No upstream issue found.
- 2026-10-27 | Avalonia 12.1.4 | unverified | Extended to Linux through X11 RandR.
- 2026-11-05 | Avalonia 12.1.4 | still-needed | Extended to macOS. Decompiled `Avalonia.Controls.dll`: `Screen` has no refresh rate; Avalonia.Native's `AvnScreen` reports only the display id. Without a monitor rate the Mac's estimate read 60.66 Hz on a 60.000 Hz panel.

## WA-AVALONIA-0016: NativeControlHost ignores render transform changes

- Status: active
- Added: 2026-10-19 (from git history)
- GnollHack version: 3.28 (428)
- Component: Avalonia
- Package: Avalonia
- Defective version: Avalonia 12.1.4 (via Avalonia.Controls.Maui 11.0.0-rc.2.26287.618)
- Platforms: Linux, macOS, Windows (Avalonia)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-11-05
- Code: `win/win32/xpl/GnollHackM/Platforms/Avalonia/GHAvaloniaWebView.cs` (`GHAvaloniaWebView.MapPositionTracking`)
- Remove when: `NativeControlHost` moves its native control when an ancestor's render transform changes, in a release GnollHack uses, and Verify removal passes.

**Symptom.** A web page in a modal stays where the modal's slide-in animation was when the
page was placed, instead of moving with the modal.

**Cause.** `NativeControlHost` positions the native window including render transforms,
but a transform change alone does not move it. ACM slides modals in with a render
transform.

**Workaround.** A tracker watches the render transform of the web view and its
ancestors and calls `TryUpdateNativeControlPosition` on its hosts after each change.

**Verify removal.** Remove the `MapPositionTracking` mapping. Build the Avalonia flavor,
use the native web view (WebView2 on Windows, or WebKitGTK on Linux with CEF off), open
DisplayFilePage, and check that the page ends up inside the modal.

Checks:
- 2026-10-23 | Avalonia 12.1.4 | unverified | No upstream issue found.
- 2026-11-05 | Avalonia 12.1.4 | unverified | The macOS flavor of the Avalonia port runs this code too; not reproduced on macOS.

## WA-AVALONIA-0017: IsEffectivelyVisible has no change event

- Status: active
- Added: 2026-10-20 (from git history)
- GnollHack version: 3.28 (428)
- Component: Avalonia
- Package: Avalonia
- Defective version: Avalonia 12.1.4 (via Avalonia.Controls.Maui 11.0.0-rc.2.26287.618)
- Platforms: Linux
- Upstream issue: https://github.com/AvaloniaUI/Avalonia/issues/15413
- Upstream status when added: reported
- Upstream status: reported
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackM/Platforms/Linux/Cef/GHCefWebViewControl.cs` (`GHCefWebViewControl.SubscribeVisibility`)
- Remove when: `IsEffectivelyVisible` raises a change notification in an Avalonia release GnollHack uses, and Verify removal passes.

**Symptom.** Without notification, the CEF browser is not told when its control is hidden
or shown through an ancestor, and CEF does not resume painting it.

**Cause.** `IsEffectivelyVisible` is not an Avalonia property and has no public change
event.

**Workaround.** `IsVisible` is watched on the control and every ancestor while it is
attached, and the browser's hidden state is updated from `IsEffectivelyVisible` after each
change.

**Verify removal.** Replace the ancestor subscriptions with the new event. Build the
Avalonia flavor for Linux with CEF, hide and show a web view through an ancestor (leave
and return to a page that has one), and check that the page paints again.

Checks:
- 2026-10-23 | Avalonia 12.1.4 | still-needed | Issue open.

## WA-AVALONIA-0018: WebKitGTK adapter ignores a cancelled navigation

- Status: active
- Added: 2026-10-20 (from git history)
- GnollHack version: 3.28 (428)
- Component: Avalonia web view adapters
- Package: Avalonia.Controls.WebView
- Defective version: Avalonia.Controls.WebView 12.1.1
- Platforms: Linux
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackM/Platforms/Avalonia/GHAvaloniaOverseerHost.cs` (`NativeWebViewHost.IgnoresNavigationCancel`); `win/win32/xpl/GnollHackX/GnollHackX/Pages/Game/OverseerPage.xaml.cs` (`OverseerPage.DisplayWebView_Navigated`)
- Remove when: The WebKitGTK adapter honors a cancelled navigation in an Avalonia.Controls.WebView release GnollHack uses, and Verify removal passes.

**Symptom.** An off-site page that the Overseer page cancels and opens in the system
browser loads in the web view anyway.

**Cause.** Avalonia's WebKitGTK adapter does not honor a navigation cancelled in the
Navigating event.

**Workaround.** After a successful navigation to an off-site target, the Overseer page
goes back, or reloads the SPA when there is no history.

**Verify removal.** Make `IgnoresNavigationCancel` return false. Build the Avalonia flavor
for Linux with CEF off (WebKitGTK), open the Overseer and follow an external link; it must
open only in the system browser.

Checks:
- 2026-10-23 | Avalonia.Controls.WebView 12.1.1 | unverified | No upstream issue found.

## WA-AVALONIA-0019: ACM Skia controls drop touches without Released or Cancelled

- Status: active
- Added: 2026-10-27
- GnollHack version: 3.32 (432)
- Component: Avalonia.Controls.Maui
- Package: Avalonia.Controls.Maui.SkiaSharp.Views
- Defective version: Avalonia.Controls.Maui.SkiaSharp.Views 11.0.0-rc.2.26287.618
- Platforms: Linux, macOS, Windows (Avalonia)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-11-07
- Code: `win/win32/xpl/GnollHackM/Platforms/Avalonia/Rendering/GHAvaloniaTouchTracker.cs` (`GHAvaloniaTouchTracker`); `win/win32/xpl/GnollHackM/Platforms/Avalonia/Rendering/GHAvaloniaCanvasControl.cs` (`GHAvaloniaCanvasControl.OnPointerPressed`); `win/win32/xpl/GnollHackM/Platforms/Avalonia/Rendering/GHAvaloniaGLControl.cs` (`GHAvaloniaGLControl.OnPointerPressed`)
- Remove when: ACM's Skia controls raise Released or Cancelled for every touch they raised Pressed for, in a release GnollHack uses, and Verify removal passes.
- Related: WA-AVALONIA-0009, WA-WINUI-0004, WA-SKIASHARP-0010

**Symptom.** After some multi-finger touches, on Steam Deck for example, a finger stays
"stuck" on the main canvas: nothing can be clicked any more, and every drag pans or
zooms the map.

**Cause.** ACM's `SKCanvasViewControl` and `SKGLViewControl` keep a set of pressed
pointers and report each touch with the pointer's own id. `OnPointerCaptureLost` removes a
pointer from the set without raising an action, and `OnPointerPressed` on a pointer that is
already pressed raises `Pressed` again for the same id, without a `Released` between them.
Avalonia raises capture loss before or instead of a release in several cases: a touch
cancel, a touch end that X11 turns into a cancel while a transient child window is active,
a disabled window, a gesture recognizer taking the pointer, and the control leaving the
visual tree with a finger down. A second mouse button pressed while the first is held
re-presses the same pointer. GamePage's touch dictionary then keeps an orphaned id.

**Workaround.** GnollHack's canvas and GL controls wrap `TouchAction` during
`OnPointerPressed` to record the id ACM raises `Pressed` for, and raise `Cancelled` for it
when the pointer loses capture without a release or is pressed again.

**Verify removal.** Delete `GHAvaloniaTouchTracker.cs` and the three pointer overrides and
the `_touchTracker` field in both controls. Build the Avalonia flavor. In a headless
Avalonia harness, or on a device, check that every `Pressed` is followed by `Released` or
`Cancelled` for the same id, before that id is pressed again, in each of these cases:
- the second of two fingers loses capture
- the control is removed from its window while a finger is down
- a mouse's left button is held while the right is clicked

Checks:
- 2026-10-27 | Avalonia.Controls.Maui.SkiaSharp.Views 11.0.0-rc.2.26287.618 | still-needed | Reproduced in Avalonia.Headless 12.1.4: stock controls leave the touch open in all three cases. No upstream issue found.
- 2026-11-05 | Avalonia.Controls.Maui.SkiaSharp.Views 11.0.0-rc.2.26287.618 | unverified | The macOS flavor of the Avalonia port runs this code too; not reproduced on macOS.
- 2026-11-07 | Avalonia.Controls.Maui.SkiaSharp.Views 11.0.0-rc.3.26301.1434 | still-needed | Since PR 247 the touch id is the pointer's id. Capture loss still removes the pointer without an action, and a pointer pressed again raises a second `Pressed` with the same id. Source read, not a run.

## WA-AVALONIA-0020: ACM modal overlays do not trap keyboard focus

- Status: active
- Added: 2026-10-27
- GnollHack version: 3.32 (432)
- Component: Avalonia.Controls.Maui
- Package: Avalonia.Controls.Maui
- Defective version: Avalonia.Controls.Maui 11.0.0-rc.2.26287.618
- Platforms: Linux, macOS, Windows (Avalonia)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-11-05
- Code: `win/win32/xpl/GnollHackM/Platforms/Avalonia/GHAvaloniaFocusGuard.cs` (`GHAvaloniaFocusGuard.ClearFocusOutsideTopPage`)
- Remove when: ACM's modal presentation keeps keyboard focus inside the top-most modal page (Tab, arrows, and a focus held by the page below) in a release GnollHack uses, and Verify removal passes. The guard stays for GnollHack's own in-page overlays; only the tag and this entry go.

**Symptom.** With a modal page open, Tab and the D-Pad move the focus ring onto the
page below, drawn over the modal, and a button of the page below that still holds focus
clicks on Space.

**Cause.** `ModalOverlayHelper.Present` adds a scrim and a wrapper to the window's root
grid and leaves the page below attached, visible and enabled, and Avalonia's tab and
directional navigation never consider what is painted above a candidate.

**Workaround.** `GHAvaloniaFocusGuard` redirects a keyboard focus change away from any
control whose center a pointer could not reach, clears a focus outside the top-most page
when a modal page is pushed or popped, and clears a covered focus on the next key,
dropping the key when the game declined it.

**Verify removal.** Make `ClearFocusOutsideTopPage` return without doing anything and
make `IsCovered` return false. Build the Avalonia flavor, open Settings from the main
page with the mouse, press Tab repeatedly and then Space: the ring must stay inside
Settings and nothing on the main page may react.

Checks:
- 2026-10-27 | Avalonia.Controls.Maui 11.0.0-rc.2.26287.618 | unverified | No upstream issue found.
- 2026-11-05 | Avalonia.Controls.Maui 11.0.0-rc.2.26287.618 | unverified | The macOS flavor of the Avalonia port runs this code too; not reproduced on macOS.

## WA-AVALONIA-0021: An animation frame that commits nothing waits for a 16 ms timer

- Status: active
- Added: 2026-10-27
- GnollHack version: 3.32 (432)
- Component: Avalonia
- Package: Avalonia
- Defective version: Avalonia 12.1.4 (via Avalonia.Controls.Maui 11.0.0-rc.2.26287.618)
- Platforms: Linux, macOS, Windows (Avalonia)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-11-06
- Code: `win/win32/xpl/GnollHackX/GnollHackX/GHApp.Rendering.cs` (`GHApp.CompositionTarget_Rendering`); `win/win32/xpl/GnollHackM/Platforms/Avalonia/Rendering/GHAvaloniaGLControl.cs` (`GHAvaloniaGLControl.RequestPresent`); `win/win32/xpl/GnollHackM/Platforms/Avalonia/Rendering/GHAvaloniaCanvasControl.cs` (`GHAvaloniaCanvasControl`); `win/win32/xpl/GnollHackM/Platforms/Avalonia/Rendering/GHAvaloniaCanvasViewHandler.cs` (`GHAvaloniaCanvasViewHandler.CreatePlatformView`); `win/win32/xpl/GnollHackM/Platforms/Avalonia/Rendering/GHAvaloniaCanvasViewHandler.cs` (`GHAvaloniaCanvasViewHandler.ConnectHandler`); `win/win32/xpl/GnollHackM/Platforms/Avalonia/Rendering/GHAvaloniaCanvasControl.cs` (`GHAvaloniaCanvasControl.RequestPaint`); `win/win32/xpl/GnollHackM/Platforms/Avalonia/Rendering/GHAvaloniaCanvasControl.cs` (`GHAvaloniaCanvasControl.RequestPresent`); `win/win32/xpl/GnollHackM/Platforms/Avalonia/Rendering/GHAvaloniaCanvasControl.cs` (`GHAvaloniaCanvasControl.FlushDeferredPaints`); `win/win32/xpl/GnollHackX/GnollHackX/Pages/Game/GamePage.Radial.cs` (`GamePage.InvalidateRadialCanvas`); `win/win32/xpl/GnollHackX/GnollHackX/Pages/MainScreen/SettingsPage.Pickers.cs` (`SettingsPage.GamepadFrameTick`)
- Remove when: An animation frame that commits nothing is followed by one at the display's next refresh in a release GnollHack uses, and Verify removal passes.

**Symptom.** At a Map FPS below the refresh rate the map judders: each skipped tick lasts
about 16 ms instead of one refresh, so frames reach the screen on a free-running clock. Raster
canvases (menus, text windows, the command page) miss the display's timing even when they
render every tick.

**Cause.** `MediaContext.RenderCore` (Avalonia `src/Avalonia.Base/Media/MediaContext.cs`)
starts `_animationsTimer`, a dispatcher timer fixed at 16 ms, when a pending
`RequestAnimationFrame` exists and the frame committed nothing. Only a committed frame makes
the next animation frame follow the compositor's render loop. A raster canvas's posted paint
runs below render priority, after its frame's render pass.

**Workaround.** Every tick of the platform frame loop commits a frame. On a tick the pacing
logic skips, `GamePage.PresentCanvasByCanvasType` makes the active canvas show its last image
again (`RequestPresent`; the GL control redraws its cached surface without painting), and a
raster canvas asked to paint inside the frame callback paints at once, before the render pass.
Raster canvases use GnollHack's `GHAvaloniaCanvasControl`, because ACM's control only posts
its paint. Its handler takes `PaintSurfaceAction` off the base control after connecting,
because the base paints into a bitmap of its own whenever the callback is set.

**Verify removal.** Make `GamePage.PresentCanvasByCanvasType` return false at once and remove
the in-callback branch of `GHAvaloniaCanvasControl.RequestPaint`. Build and deploy the Linux
flavor, set Map FPS 45 on a 90 Hz display, and run the in-game performance test. The
workaround is still needed if the callback intervals after skipped ticks cluster at 15 to
17 ms in the frame timeline CSV.

Checks:
- 2026-10-27 | Avalonia 12.1.4 | still-needed | Measured on a Steam Deck OLED in Desktop Mode, before the workaround: 15.75 ms median after skipped ticks. No upstream issue found.
- 2026-11-02 | Avalonia 12.1.4 | unverified | SettingsPage's command radial repaints from the frame tick as GamePage's does.
- 2026-11-05 | Avalonia 12.1.4 | unverified | The macOS flavor of the Avalonia port runs this code too; not reproduced on macOS.
- 2026-11-06 | Avalonia 12.1.4 | still-needed | Takes over GHAvaloniaCanvasControl from WA-AVALONIA-0010 with Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434, whose canvas control still has no immediate paint inside the frame callback. Source read, not a run.

## WA-AVALONIA-0022: FileResult.OpenReadAsync throws for ACM's file picker results

- Status: active
- Added: 2026-10-30
- GnollHack version: 3.32 (432)
- Component: Avalonia.Controls.Maui
- Package: Avalonia.Controls.Maui.Essentials
- Defective version: Avalonia.Controls.Maui.Essentials 11.0.0-rc.2.26287.618
- Platforms: Linux, macOS, Windows (Avalonia)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-11-05
- Code: `win/win32/xpl/GnollHackX/GnollHackX/AppUtils.cs` (`AppUtils.OpenPickedFileAsync`)
- Remove when: `FileResult.OpenReadAsync`, called through a `FileResult` reference, works on the Avalonia flavor in a release GnollHack uses, and Verify removal passes.

**Symptom.** Import Saved Games, Import Replays and the Key Bindings screen's template Import
fail with an error as soon as a file is chosen.

**Cause.** `AvaloniaFileResult` only shadows `OpenReadAsync`, as
`FileBase.PlatformOpenReadAsync` is internal. A call through a `FileResult` reference, which
is what `FilePicker.PickAsync` returns, runs the base method, and on portable Essentials that
throws (`FileSystem.netstandard.cs`). The class's documentation says so. Read in source; the
failure itself was not run before the workaround.

**Workaround.** `AppUtils.OpenPickedFileAsync` opens `FileResult.FullPath` directly on the
Avalonia flavor, where picked files have local paths.

**Verify removal.** Make `AppUtils.OpenPickedFileAsync` call `file.OpenReadAsync()` everywhere.
Build the Avalonia flavor, and import a saved game with the system's dialog. The import must
succeed. Then, on the Key Bindings screen, choose **Templates**, **Import...** and pick two
shared `.gnhkeys` files at once: this is the only caller of `FilePicker.PickMultipleAsync`,
whose results go through the same method, and both templates must import.

Checks:
- 2026-10-30 | Avalonia.Controls.Maui.Essentials 11.0.0-rc.2.26287.618 | still-needed | Read in the decompiled package and MAUI's source; no upstream issue found.
- 2026-11-05 | Avalonia.Controls.Maui.Essentials 11.0.0-rc.2.26287.618 | unverified | The macOS flavor of the Avalonia port runs this code too; not reproduced on macOS.

## WA-AVALONIA-0023: IBus's Destroy reply reaches Sentry as an unobserved exception

- Status: active
- Added: 2026-10-31
- GnollHack version: 3.34 (434)
- Component: Avalonia
- Package: Avalonia
- Defective version: Avalonia 12.1.4
- Platforms: Linux (Avalonia)
- Upstream issue: https://github.com/AvaloniaUI/Avalonia/issues/22564
- Upstream status when added: fixed-unreleased
- Upstream status: fixed-unreleased
- Fixed upstream in: https://github.com/AvaloniaUI/Avalonia/pull/22594
- Last checked: 2026-10-31
- Code: `win/win32/xpl/GnollHackM/Platforms/Linux/GHIBusDestroyReplyFilter.cs` (`GHIBusDestroyReplyFilter`); `win/win32/xpl/GnollHackM/Platforms/Avalonia/GHAvaloniaSentry.cs` (`GHAvaloniaSentry.Init`)
- Remove when: GnollHack uses an Avalonia release containing pull request 22594, and Verify removal passes.
- Related: GNOLLHACK-J1

**Symptom.** On Linux with IBus, closing the window sends Sentry an unhandled
`UnobservedTaskException`: `Method Destroy is not implemented on interface
org.freedesktop.IBus.Service`, and marks the session as unhandled. Players see nothing.

**Cause.** `ibus_portal_context_handle_destroy` in IBus's `portal.c` destroys the context and
returns `FALSE`, so the code `gdbus-codegen` generates replies UnknownMethod. Avalonia's
`DBusTextInputMethodBase.Dispose` awaits the call inside a `try`/`catch`, but resumes on the
dispatcher, which has already stopped at exit, so the faulted task is never observed.

**Workaround.** A Sentry exception filter drops this exception, matched by exact type name and
message. Any other D-Bus error is still reported.

**Verify removal.** With the Avalonia release containing the fix, remove the
`AddExceptionFilter` call, its filter class, `GHIBusDestroyReplyFilter.cs`, its unit tests and
test project link. Publish the Linux build, run it on a desktop using IBus, focus a text box,
and close the window five times. No new event may reach GNOLLHACK-J1. The reproduction in the
upstream issue must print only "Exited".

Checks:
- 2026-10-31 | Avalonia 12.1.4 | still-needed | Fix merged to main in pull request 22594, labeled for a 12.1.x backport; 12.1.4 is the newest release and does not contain it.

## WA-AVALONIA-0024: ACM raises a tap when the pointer goes down

- Status: active
- Added: 2026-11-02
- GnollHack version: 3.35 (435)
- Component: Avalonia.Controls.Maui
- Package: Avalonia.Controls.Maui
- Defective version: Avalonia.Controls.Maui 11.0.0-rc.2.26287.618
- Platforms: Linux, macOS, Windows (Avalonia)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-11-05
- Code: `win/win32/xpl/GnollHackX/GnollHackX/Pages/MainScreen/SettingsPage.Pickers.cs` (`SettingsPage.AddSettingsListTap`)
- Remove when: ACM raises a single tap when the pointer comes up, as MAUI's other platforms do, in a release GnollHack uses, and Verify removal passes.

**Symptom.** In the controller's list popup on Settings, putting a finger on a row to scroll
the list chooses that row at once and closes the list.

**Cause.** `AvaloniaGesturePlatformManager.OnPointerPressed` raises `Tapped` for a
single-tap `TapGestureRecognizer` from the pointer-pressed event, and marks the event handled.
MAUI's Android, iOS and WinUI handlers raise it after the pointer comes up.

**Workaround.** On Avalonia the list rows use a `PointerGestureRecognizer` and choose a row
when the pointer comes up over the row it went down on, within 12 DIP. A touch that scrolls the
list is captured by the `ScrollViewer`, so its release never reaches the row. The remove target
"×" of a row in the Recent Engrave Texts list works the same way.

**Verify removal.** In `SettingsPage.AddSettingsListTap`, use the `TapGestureRecognizer` branch on
Avalonia too. Package the Linux build and deploy it to the Steam Deck. In Settings, open Grid
Opacity's list with the controller's A, then drag the list with a finger starting on a row: the
list must scroll, and nothing may be chosen. A tap on a row must still choose it. In the list that
Quick Engrave Text's ▼ button opens, a drag starting on a "×" must not remove the entry.

Checks:
- 2026-11-02 | Avalonia.Controls.Maui 11.0.0-rc.2.26287.618 | still-needed | Read in the decompiled `AvaloniaGesturePlatformManager.OnPointerPressed`. No upstream issue found: searched AvaloniaUI/Avalonia.Controls.Maui for TapGestureRecognizer.
- 2026-11-05 | Avalonia.Controls.Maui 11.0.0-rc.2.26287.618 | unverified | The macOS flavor of the Avalonia port runs this code too; not reproduced on macOS.

## WA-AVALONIA-0025: Avalonia.Native reports every macOS screen at scaling 1, in points

- Status: active
- Added: 2026-11-04
- GnollHack version: 3.37 (437)
- Component: Avalonia
- Package: Avalonia.Native
- Defective version: Avalonia.Native 12.1.4 (via Avalonia.Controls.Maui 11.0.0-rc.2.26287.618)
- Platforms: macOS (Avalonia)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-11-04
- Code: `win/win32/xpl/GnollHackM/Platforms/Avalonia/Essentials/GHAvaloniaDeviceDisplay.cs` (`GHAvaloniaDeviceDisplay.UpdateFromWindow`)
- Remove when: Avalonia.Native reports a macOS screen's backing scale factor as its scaling and its bounds in pixels, in a release GnollHack uses, and Verify removal passes.

**Symptom.** On a Retina Mac, everything the game draws with SkiaSharp at a size scaled by
`GHApp.DisplayDensity` is half as large as it should be: CustomLabel texts, and the texts on
the map, which also sit off their tiles. Text drawn by XAML controls is the right size.

**Cause.** `Screens::GetScreen` in `native/Avalonia.Native/src/OSX/Screens.mm` sets
`ret->Scaling = 1` for every screen and takes the bounds and working area from the `NSScreen`'s
`frame` and `visibleFrame`, which are in points. `AvnScreen.Refresh` passes both through, so
`Screen.Scaling` is 1 and `Screen.Bounds` is in points. `TopLevel.RenderScaling` is the window's
backing scale factor, 2 on Retina, and the canvases size their surfaces from it, so the
surfaces are in pixels while `DisplayDensity` stays 1.

**Workaround.** On macOS, `UpdateFromWindow` takes the density from `window.RenderScaling` and
multiplies the screen's width and height by it. `window.ScalingChanged` already calls
`UpdateFromWindow`, so moving the window to a display with another scale factor is followed.

**Verify removal.** Remove the `#if MACOS` block in `UpdateFromWindow`, publish `osx-arm64` and
run it on a Retina Mac: the game's labels on the main screen and the texts on the map must be
the same size relative to the window as in the Windows app, and the map texts must sit on
their tiles.

Checks:
- 2026-11-04 | Avalonia.Native 12.1.4 | still-needed | Read `Screens.mm` and `ScreenImpl.cs` at commit 2d79ba55fae1b1e71c69f93a668080c9029e6a31 (the shipped `Avalonia.Native.dll`'s product version). No upstream issue found: searched AvaloniaUI/Avalonia for macOS Screen Scaling and Screen.Scaling.

## WA-AVALONIA-0026: Avalonia's WKWebView adapter answers no file input

- Status: active
- Added: 2026-11-05
- GnollHack version: 3.37 (437)
- Component: Avalonia
- Package: Avalonia.Controls.WebView
- Defective version: Avalonia.Controls.WebView 12.1.1 (via Avalonia.Controls.Maui 11.0.0-rc.2.26287.618)
- Platforms: macOS (Avalonia)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-11-05
- Code: `win/win32/xpl/GnollHackM/Platforms/Avalonia/GHAvaloniaOverseerHost.cs` (`NativeWebViewHost.FileInputScript`, `NativeWebViewHost.PickAndDeliverFilesAsync`)
- Remove when: Avalonia's WKWebView adapter answers a file input with an open panel, in a release GnollHack uses, and Verify removal passes.

**Symptom.** In the macOS flavor, the Gnoll Overseer's `+` attach button does nothing. The SPA
clicks a hidden `<input type="file">`, and no file dialog opens.

**Cause.** WKWebView shows a file input's chooser only through its `WKUIDelegate`'s
`webView:runOpenPanelWithParameters:initiatedByFrame:completionHandler:`. Avalonia.Controls.WebView
12.1.1 sets no UI delegate: its assembly has the strings `WKWebView` and `invokeCSharpAction`, but
no `UIDelegate`, `runOpenPanel` or `runJavaScriptAlertPanel`. JavaScript alerts and confirms do
nothing either; the Overseer does not use them. CEF on Linux and WebView2 on Windows have their
own chooser hooks, which GnollHack answers.

**Workaround.** For the Overseer page on the WKWebView adapter, `NativeWebViewHost` injects
`FileInputScript`: a capture-phase click listener that cancels a file input's click and posts
`gnollhack_host_pick_files` with the input's `multiple` and `accept` through `invokeCSharpAction`.
`PickAndDeliverFilesAsync` opens GnollHack's file dialog when a controller is in use, and the
system's open panel otherwise. It reads up to 5 files of at most 20 MB each and passes them as
`{ name, type, dataUrl }` entries to the SPA's `window.__gnollhackReceiveFiles`, the entry point
the iOS picker uses.

**Verify removal.** Remove `FileInputScript` from `NativeWebViewHost.OnPageLoaded`, publish
`osx-arm64`, and in a game open Gnoll Overseer and press `+`: a file dialog must open, and a
picked `.png` must appear as an attachment.

Checks:
- 2026-11-05 | Avalonia.Controls.WebView 12.1.1 | still-needed | Searched `lib/net10.0/Avalonia.Controls.WebView.dll` for the selector strings in both ASCII and UTF-16; the user's Mac run found the `+` button dead (task `mac_avalonia_readiness_review`, round A, M3). No upstream issue found.

## WA-AVALONIA-0027: A full-screen window keeps its size after a display mode change

- Status: active
- Added: 2026-11-06
- GnollHack version: 3.39 (439)
- Component: Avalonia
- Package: Avalonia.Win32
- Defective version: Avalonia.Win32 12.1.4
- Platforms: Windows (Avalonia)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-11-06
- Code: `win/win32/xpl/GnollHackM/Platforms/Avalonia/GHAvaloniaWindowHooks.cs` (`GHAvaloniaWindowHooks.RefitFullScreen`)
- Remove when: Avalonia resizes a full-screen window to its screen's new bounds after `WM_DISPLAYCHANGE`, in a release GnollHack uses, and Verify removal passes.

**Symptom.** With a Screen Resolution other than the desktop's, the game's full-screen window
keeps the size it had before the mode change. At a lower resolution the picture extends past the
right and bottom edges, and a different aspect ratio leaves a black bar on the left.

**Cause.** `WindowImpl.SetFullScreen` in Avalonia.Win32 12.1.4 sizes the window to its screen's
`Bounds` only when it enters full screen. On `WM_DISPLAYCHANGE`, `Win32Platform.WndProc` only
refreshes the screen list (`Screen.OnChanged`) and the render timer's rate; nothing resizes a window
that is already full screen. WinUI 3's full-screen presenter follows the display.

**Workaround.** `GHAvaloniaWindowHooks` compares the full-screen window's pixel bounds with its
screen's when the window opens, when `Screens.Changed` is raised, and on the next activation after a
change that came while the window was inactive. On a mismatch it sets `WindowState` to `Normal` and
back to `FullScreen`, which reruns `SetFullScreen` with the current bounds. Setting `WindowState`
activates the window, so an inactive window waits: on Alt+Tab the game reverts the resolution while
losing focus.

**Verify removal.** Remove the `AttachFullScreenRefit` call, build `win-x64`, set a Screen
Resolution lower than the desktop's with Windowed Mode off, and restart: the picture must fill the
screen exactly, and again after Alt+Tab away and back.

Checks:
- 2026-11-06 | Avalonia.Win32 12.1.4 | still-needed | Round B M3 of `windows_avalonia_parity_research` failed as described; decompiled `WindowImpl.SetFullScreen` and `Win32Platform.WndProc` confirm the cause. No upstream issue found.

## WA-AVALONIA-0028: ACM's entry does not report caret moves back to the Entry

- Status: active
- Added: 2026-12-02
- GnollHack version: 3.49 (449)
- Component: Avalonia.Controls.Maui
- Package: Avalonia.Controls.Maui
- Defective version: Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434
- Platforms: Linux, macOS, Windows (Avalonia)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-12-02
- Code: `win/win32/xpl/GnollHackX/GnollHackX/Pages/Game/GamePage.GetLine.cs` (`GamePage.SetGetLineInitialSelection`); `win/win32/xpl/GnollHackX/GnollHackX/Pages/Game/GamePage.MenuCanvas.cs` (`GamePage.SelectMenuCountEntryText`); `win/win32/xpl/GnollHackX/GnollHackX/Pages/MainScreen/KeyBindingsPage.xaml.cs` (`KeyBindingsPage.SelectPopupEntryText`)
- Remove when: ACM's `EntryHandler` copies the text box's caret and selection into `CursorPosition` and `SelectionLength`, as MAUI's Android, iOS and WinUI handlers do, in a release GnollHack uses, and Verify removal passes.

**Symptom.** Opening the same level annotation twice in a row (`#annotate`, Cancel, `#annotate`)
puts the caret at the start of the pre-filled text instead of after it. Found by reading ACM's
handler, not yet seen running.

**Cause.** ACM's `EntryHandler` maps `CursorPosition` and `SelectionLength` to the Avalonia
`TextBox`, but nothing maps them back: it does not handle `MauiEntry.SelectionChanged`. After the
player moves the caret, or the text is replaced, the `Entry` still holds the last values set in
code, and setting the same value again maps nothing. `EntryExtensions.UpdateCursorPosition` also
returns early while `SelectionLength` is above zero.

**Workaround.** `SetGetLineInitialSelection` sets `SelectionLength` and `CursorPosition` to `0`
first, then sets the caret or the selection length it wants, so the last assignment is always a
change and the selection is empty before the caret moves. `SelectMenuCountEntryText` does the same before
selecting the menu count entry's number, and `KeyBindingsPage.SelectPopupEntryText` before selecting the
suggested or current name in the Key Bindings screen's New Template and Rename Template popups.

**Verify removal.** Drop the two zeroing assignments. On the Avalonia Windows build, run
`#annotate`, type `abc`, press OK; then `#annotate`, Cancel, `#annotate`: the caret must be after
`abc` both times. With `#call`, the second prompt for the same type must have the whole name
selected. With a stack of more than 100 items, open the count dialog twice in a row on the same
stack: the number must be selected both times. On the Key Bindings screen, open Templates, New..., Cancel,
New... again: the suggested name must be selected both times.

Checks:
- 2026-12-02 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | still-needed | Read in `Handlers/EntryHandler.cs` and `Extensions/EntryExtensions.cs` at that tag, and on main at 270ad1a: no `SelectionChanged` handler. No upstream issue found: searched AvaloniaUI/Avalonia.Controls.Maui issues and pull requests for CursorPosition and SelectionLength.

## WA-AVALONIA-0029: KeySymbol is null for many keys on X11

- Status: active
- Added: 2026-12-16
- GnollHack version: 3.57 (457)
- Component: Avalonia
- Package: Avalonia.X11
- Defective version: Avalonia.X11 12.1.4
- Platforms: Linux
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-12-16
- Code: `win/win32/xpl/GnollHackM/Platforms/Avalonia/GHAvaloniaKeyboard.cs` (`GHAvaloniaKeyboard.KeyUnderModifiers`)
- Remove when: Avalonia's X11 backend gives `KeyEventArgs.KeySymbol` for every keysym that has a character, in a release GnollHack uses, and Verify removal passes.

**Symptom.** With a Finnish keymap as the only layout, `KeyDown` for the Ö key has a null `KeySymbol`, and so do
Shift+1 (`!`) and the other shifted digits. Alt+Ö reached the game as a plain ö, and Ctrl+Ö as Ctrl+;.

**Cause.** `X11Window.LookUpKeyXkb` returns the symbol only when `X11KeyTransform` has a key for the keysym, in the
current group or another one. For any other keysym it returns `Key.None` and null, although it has computed the
symbol.

**Workaround.** With Ctrl or Alt, `KeyUnderModifiers` takes the character from the live keymap through
`GHX11KeyboardLayout`, which the Key Bindings screen also shows, instead of from `KeySymbol`.

**Verify removal.** Make `KeyUnderModifiers` use `KeySymbol` when it is not null and the layout only otherwise, and log a
line when it is null for a key of the alphanumeric block. On X11 with a Finnish keymap alone, press Alt+Ö, Ctrl+Ö and
Ctrl+Shift+1: no line may be logged.

Checks:
- 2026-12-16 | Avalonia.X11 12.1.4 | still-needed | Read in `src/Avalonia.X11/X11Window.Ime.cs` and `X11KeyTransform.cs` at tag 12.1.4, and on master at c4d24e9dab. Computed for ten XKB layouts with libxkbcommon. No upstream issue found: searched AvaloniaUI/Avalonia for KeySymbol.

## WA-AVALONIA-0030: ACM's CollectionView cannot build rows from a DataTemplateSelector

- Status: active
- Added: 2026-12-19
- GnollHack version: 3.62 (462)
- Component: Avalonia.Controls.Maui
- Package: Avalonia.Controls.Maui
- Defective version: Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434
- Platforms: Linux, macOS, Windows (Avalonia)
- Upstream issue: none (report drafted, not filed)
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-12-19
- Code: `win/win32/xpl/GnollHackX/GnollHackX/Pages/MainScreen/KeyBindingsPage.xaml.cs` (`KeyBindingsPage.CreateListTemplate`); `win/win32/xpl/GnollHackX/GnollHackX/Pages/MainScreen/KeyBindingsPage.xaml.cs` (`KeyBindingsListRowView`)
- Remove when: an ACM release that GnollHack uses resolves a DataTemplateSelector in its CollectionView, and Verify removal passes.

**Symptom.** On the Key Bindings page the Actions panel and the action picker popup list nothing: no headers, no
rows, no empty view. Nothing is logged.

**Cause.** ACM's `CollectionViewExtensions.UpdateItemTemplate` builds every row with
`itemsView.ItemTemplate.CreateContent()`. For a `DataTemplateSelector`, MAUI's `ElementTemplate.CreateContent`
throws "Cannot call CreateContent directly on a DataTemplateSelector". Only ACM's Compatibility ListView resolves
selectors.

**Workaround.** On Avalonia the two lists use one `DataTemplate` whose `KeyBindingsListRowView` shows a header row
or an action row by its item. MAUI keeps `KeyBindingsListTemplateSelector`.

**Verify removal.** Make `CreateListTemplate` return `new KeyBindingsListTemplateSelector(host)` on Avalonia too.
Build the Avalonia Windows flavor and open Settings, Key Bindings, Edit. The Actions panel must list the
categories and their actions, and Change on a key must open a picker that lists actions.

Checks:
- 2026-12-19 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | unverified | Read in `src/Avalonia.Controls.Maui/Extensions/CollectionViewExtensions.cs` at tag 11.0.0-rc.3.26301.1434 and on main at 9e85eff4; MAUI's `ElementTemplate.CreateContent` rejects selectors. No upstream issue found: searched AvaloniaUI/Avalonia.Controls.Maui for DataTemplateSelector. Device check M1 pending.
- 2026-12-19 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | still-needed | Device checks M1 and M2 (plans: hyvanmielenpelit/GnollHack/2026-12-19/key_bindings_avalonia_list) passed on Avalonia Windows with the workaround; without it the lists were empty on the Mac and on Windows.

## WA-AVALONIA-0031: ACM measures a flat button narrower than its text

- Status: active
- Added: 2026-12-19
- GnollHack version: 3.62 (462)
- Component: Avalonia.Controls.Maui
- Package: Avalonia.Controls.Maui
- Defective version: Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434
- Platforms: macOS, Windows (Avalonia)
- Upstream issue: https://github.com/AvaloniaUI/Avalonia.Controls.Maui/pull/248
- Upstream status when added: fixed-unreleased
- Upstream status: fixed-unreleased
- Fixed upstream in: https://github.com/AvaloniaUI/Avalonia.Controls.Maui/pull/248
- Last checked: 2026-12-19
- Code: `win/win32/xpl/GnollHackX/GnollHackX/Controls/GHFlatButton.cs` (`GHFlatButton.UpdateWidth`)
- Remove when: an ACM release that GnollHack uses contains commit 270ad1a2 (PR #248), and Verify removal passes.
- Related: WA-AVALONIA-0030

**Symptom.** On the Key Bindings page the inspector card's Change, Add, Clear and Restore buttons draw their text
past the right side of their outline: "Clear" loses its last letter, and "Change" touches the outline. Seen on the
macOS and Windows Avalonia builds.

**Cause.** `KeyBindingsPage` changes these buttons' font size, padding and glyph after they are first laid out.
In ACM, invalidating a view's measure (`ViewHandler.MapInvalidateMeasure`, then `MauiView.InvalidateMeasure`)
reaches only that view's own Avalonia control, so its ancestors keep their measured sizes. With a natural width,
the outline kept its first, narrower size. With an explicit `WidthRequest` on the outline alone, the outlines grew,
but the `StackLayout` holding them still placed them at their old widths, so they overlapped. ACM commit 270ad1a2
("Invalidate ancestor measures when a MAUI view's measure is invalidated", PR #248) propagates the invalidation,
but it is in no ACM release. DejaVu Sans Mono has the glyphs, so a font fallback is not the cause.

**Workaround.** On Avalonia, `GHFlatButton.UpdateWidth` runs whenever the text, glyph, icon, font size or padding
change. It sets the outline's `WidthRequest` from Skia widths of the text and glyph, the padding and the outline.
When that width changes, it invalidates the measure of the outline and of every ancestor up to the page. A button
showing a glyph or icon alone, or built before the typefaces are loaded, keeps its natural width.

**Verify removal.** Remove the `UpdateWidth` calls on Avalonia, build the Avalonia Windows flavor, open Settings,
Key Bindings, Edit, click a key on the drawn keyboard, and resize the window across the inspector's layouts. Every
inspector button's text and glyph must stay inside its outline.

Checks:
- 2026-12-19 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | unverified | Seen on the Mac and on Avalonia Windows (user screenshots). An outline width without the ancestor invalidation made the buttons overlap on Avalonia Windows. Read `ViewHandler.MapInvalidateMeasure` and `MauiView.InvalidateMeasure` at the tag; `git tag --contains 270ad1a2` lists no tag in the ACM clone. No upstream issue: 270ad1a2 on main covers it.
- 2026-12-19 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | still-needed | Device check M3 (key_bindings_avalonia_list) passed on the Mac, and the buttons looked right on Avalonia Windows. Without the outline width the texts clipped, and without the ancestor invalidation the buttons overlapped (user screenshots).

## WA-AVALONIA-0032: ACM's label drops its formatted text when a property named Text changes

- Status: active
- Added: 2026-12-19
- GnollHack version: 3.62 (462)
- Component: Avalonia.Controls.Maui
- Package: Avalonia.Controls.Maui
- Defective version: Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434
- Platforms: Linux, macOS, Windows (Avalonia)
- Upstream issue: none (report drafted, not filed)
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-12-19
- Code: `win/win32/xpl/GnollHackX/GnollHackX/Pages/MainScreen/KeyBindingsPage.xaml.cs` (`KeyBindingsPage.SetInspectorLine`)
- Remove when: an ACM release that GnollHack uses keeps a label's FormattedText when its Text mapping runs, and Verify removal passes.
- Related: WA-AVALONIA-0030, WA-AVALONIA-0031

**Symptom.** On the Key Bindings page the text line of the inspector card (the action's name, context, description
and default) stays blank after a key or an action is selected. Seen on Avalonia Windows; the Mac showed the same.

**Cause.** `ToolTipProperties.TextProperty` is an attached property named "Text", so setting a label's tooltip makes
MAUI's `Element.OnBindablePropertySet` update the handler's "Text" mapping. ACM's `LabelHandler.MapText` calls
`UpdateTextPlainText`, which clears the TextBlock's runs and sets its plain Text, without checking for
FormattedText (MAUI's own Controls-level `Label.MapText` checks `HasFormattedTextSpans`). A Debug trace on Avalonia
Windows showed `MapFormattedText` adding the runs and `MapText`, called from `ToolTipProperties.SetText`, removing
them right after, on every selection whose tooltip text changed.

**Workaround.** On Avalonia the inspector line's tooltip is set on its parent grid (`InspectorLineGrid`), whose
handler has no Text mapping, instead of on the formatted label.

**Verify removal.** Set the tooltip on `InspectorLineLabel` on Avalonia too, build the Avalonia Windows flavor, open
Settings, Key Bindings, Edit, and click several keys on the drawn keyboard. The inspector card must show each key's
action name and description.

Checks:
- 2026-12-19 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | unverified | Read `LabelHandler.MapText` and `UpdateTextPlainText` at the tag; a Debug trace of the TextBlock's runs on Avalonia Windows showed the clearing with its call stack. No upstream issue found: searched AvaloniaUI/Avalonia.Controls.Maui for FormattedText.
- 2026-12-19 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | still-needed | Device check M1 (key_bindings_avalonia_list) passed on Avalonia Windows with the workaround; without it the trace showed the runs removed and the line stayed blank.

## WA-AVALONIA-0033: ACM's label keeps its old line height when its font size changes

- Status: active
- Added: 2026-12-22
- GnollHack version: 3.64 (464)
- Component: Avalonia.Controls.Maui
- Package: Avalonia.Controls.Maui
- Defective version: Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434
- Platforms: Linux, macOS, Windows (Avalonia)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-12-22
- Code: `win/win32/xpl/GnollHackM/Platforms/Avalonia/GHAvaloniaHandlerMappings.cs` (`GHAvaloniaHandlerMappings.MapLabelLineHeight`)
- Remove when: an ACM release that GnollHack uses updates the line height when the font changes, and Verify removal passes.
- Related: WA-MAUI-0040

**Symptom.** After a label with a `LineHeight` gets a larger `FontSize`, its lines keep the old spacing and can overlap.
Expected from the source; seen on WinUI 3, whose handler does the same.

**Cause.** ACM's `UpdateLineHeight` sets the TextBlock's `LineHeight`, a length in pixels, to the label's `LineHeight`
times the current font size, and `LabelHandler.MapFont` does not set it again.

**Workaround.** `MapLabelLineHeight`, appended to the `Font` mapping, updates `LineHeight` for labels that have one.

**Verify removal.** Remove the tagged mapping. Then:
- Build an Avalonia flavor and start a game in wizard mode with Screen Scale at 100%.
- From the game menu open Settings, set Screen Scale to 200% and close Settings.
- Press Ctrl+W and click the red X: the two lines of the Cancel Wish popup must not overlap, and no letter may be
  cut off at the top.

Checks:
- 2026-12-22 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | unverified | Read `LabelHandler.MapFont` and `UpdateLineHeight` at the tag; not seen on a device.

## WA-AVALONIA-0034: A modal push completes when its slide-in starts

- Status: active
- Added: 2026-12-23
- GnollHack version: 3.65 (465)
- Component: Avalonia.Controls.Maui
- Package: Avalonia.Controls.Maui
- Defective version: Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434
- Platforms: Linux, macOS, Windows (Avalonia)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-12-23
- Code: `win/win32/xpl/GnollHackX/GnollHackX/MainPage.xaml.cs` (`MainPage.HideCarouselIfCovered`)
- Remove when: `PushModalAsync` completes after the slide-in in an ACM release GnollHack uses, and Verify removal passes.

**Symptom.** Code that runs after `await PushModalAsync(page)` runs while the page is still sliding in. Hiding the main
menu's carousel there left a black background for the length of the slide.

**Cause.** `ModalOverlayHelper.Present` is `async void`: it animates the page for 400 ms, and the `ModalPushed` handler
that calls it returns when the slide starts, so the push completes then. MAUI's iOS and Android pushes complete after
their animations.

**Workaround.** `HideCarouselIfCovered` hides the carousel `GHConstants.AvaloniaModalPushSlideWaitMs` after the push,
unless the carousel was shown again or another hide was requested in the meantime.

**Verify removal.** Remove the `GNH_AVALONIA` branch, so that `HideCarouselNowIfCovered` runs at once. Build an Avalonia
flavor and open Settings from the main menu: the main menu picture must stay behind the page while it slides up.

Checks:
- 2026-12-23 | Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 | unverified | Read `ModalOverlayHelper.Present` and `WindowHandler.OnModalPushed` at the tag; not seen on a device until runbook check M2 of carousel_black_on_play_game passes. No upstream issue found.
