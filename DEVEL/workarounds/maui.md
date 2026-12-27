# .NET MAUI Workarounds

- Component: .NET MAUI (Microsoft.Maui.Controls, Microsoft.Maui.Core, Microsoft.Maui.Essentials)
- Upstream: https://github.com/dotnet/maui
- ID prefix: WA-MAUI

Entries follow the schema in [README.md](README.md). Append workarounds before the
`<!-- known-issues -->` line if there is one, otherwise at the end of the file, and known
issues at the end of the file. Never renumber or reuse an ID.

<!-- entries -->

## WA-MAUI-0001: Border animates its size and position changes on iOS

- Status: removed
- Added: 2024-08-16 (from git history)
- GnollHack version: 2.6 (206)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: unknown
- Platforms: iOS
- Upstream issue: https://github.com/dotnet/maui/issues/15363, https://github.com/dotnet/maui/issues/18204
- Upstream status when added: released
- Upstream status: released
- Fixed upstream in: 8.0.70, 9.0.0-preview.7 (https://github.com/dotnet/maui/pull/23156, for #18204)
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackM/Platforms/iOS/NotAnimatedBorderHandler.cs` (`NotAnimatedBorderHandler.BorderContentView.LayoutSubviews`); `win/win32/xpl/GnollHackM/MauiProgram.cs` (`CreateMauiApp`, `AddHandler<Border, NotAnimatedBorderHandler>`)
- Remove when: Verify removal passes on the Microsoft.Maui.Controls version GnollHack uses.
- Related: WA-MAUI-0002
- Removed: 2026-10-23, 3.31 (431)

**Symptom.** When a Border changes size, its stroke and background visibly animate to the
new bounds and position instead of snapping, so the border lags behind its content.

**Cause.** MAUI's iOS border layer (`MauiCALayer`) receives implicit Core Animation
`bounds` and `position` animations on resize. Both cited issues were closed as completed
before this workaround landed (#18204 by PR 23156, in 8.0.70 and 9.0.0-preview.7; #15363
without a linked PR), so the workaround was added on a .NET 9 preview workload that may
already have contained those fixes. Whether it is still needed is unknown.

**Workaround.** A `BorderHandler` subclass creates a `ContentView` whose `LayoutSubviews`
removes the `bounds` and `position` animations from the `MauiCALayer` sublayer before
laying out. It is registered for every `Border` on iOS.

**Verify removal.** Remove the `AddHandler<Border, NotAnimatedBorderHandler>`
registration. Then:
- Build for iOS and run on a device.
- Open pages and popups whose Border elements resize or appear (menus, message popups,
  settings info popups), and confirm no Border animates its size or position.

Checks:
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | unverified | Both issues closed as completed; fix for #18204 released in 8.0.70. Possibly obsolete.
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | removed | Handler and registration removed: at 10.0.120 MauiCALayer.AddAnimation is an empty override, so the layer has no bounds or position animation to strip. Builds pass; device-tested on iOS by the user, works without the workaround.

## WA-MAUI-0002: Button title crossfades when its text changes on iOS

- Status: active
- Added: 2026-07-15 (from git history)
- GnollHack version: 3.3 (396)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 10.0.51
- Platforms: iOS
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: released
- Fixed upstream in: 11.0.20 (https://github.com/dotnet/maui/pull/40348, title changes only)
- Last checked: 2026-12-22
- Code: `win/win32/xpl/GnollHackM/Platforms/iOS/NotAnimatedButtonHandler.cs` (`NotAnimatedButtonHandler.NotAnimatedUIButton`); `win/win32/xpl/GnollHackM/MauiProgram.cs` (`CreateMauiApp`, `AddHandler<Button, NotAnimatedButtonHandler>`)
- Remove when: Verify removal passes on the Microsoft.Maui.Controls version GnollHack uses.
- Related: WA-MAUI-0001

**Symptom.** Button text fades in when it changes, or when the button's parent becomes
visible, instead of appearing at once.

**Cause.** MAUI's iOS ButtonHandler drives `UIButton` through `UIButtonConfiguration`,
and since iOS 15 a configuration-based button crossfades its title label on title changes
and during layout.

**Workaround.** A `ButtonHandler` subclass creates a `UIButton` whose `SetTitle` and
`LayoutSubviews` run inside `UIView.PerformWithoutAnimation`. It is registered for every
`Button` on iOS.

**Verify removal.** Remove the `AddHandler<Button, NotAnimatedButtonHandler>`
registration. Then:
- Build for iOS and run on a device.
- Show pages and popups containing buttons, and change button texts (for example the
  game's command buttons), and confirm the text appears without a fade.

Checks:
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | still-needed | No upstream issue; ButtonHandler.iOS.cs unchanged on main since 10.0.120.
- 2026-12-22 | Microsoft.Maui.Controls 11.0.20 | unverified | dotnet/maui#40348 wraps SetTitle in UIView.PerformWithoutAnimation, in Button's UpdateText. It does not cover the fade during layout when a parent becomes visible. Source reading; needs an iOS device test.

## WA-MAUI-0003: IsOn mapping recolors and re-animates the Liquid Glass UISwitch mid-toggle

- Status: active
- Added: 2026-10-23 (from git history)
- GnollHack version: 3.30 (430)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 10.0.120
- Platforms: iOS
- Upstream issue: https://github.com/dotnet/maui/issues/34560
- Upstream status when added: reported
- Upstream status: released
- Fixed upstream in: 11.0.20 (https://github.com/dotnet/maui/pull/40185)
- Last checked: 2026-12-22
- Code: `win/win32/xpl/GnollHackM/App.xaml.cs` (`App` constructor, SwitchHandler `IsOn` and `TrackColor` mappings)
- Remove when: A Microsoft.Maui.Controls release fixes dotnet/maui#34560, and Verify removal passes.

**Symptom.** On iOS 26 and later, toggling a Switch glitches: the Liquid Glass switch is
recolored and its toggle animation restarts while UIKit is still animating it.

**Cause.** MAUI's default `IsOn` mapping also forces a `TrackColor` update, which writes
`OnTintColor` and a private track subview, and re-issues an animated `SetState` in the
middle of UIKit's own toggle animation.

**Workaround.** `SwitchHandler.Mapper.ModifyMapping` replaces the `IsOn` mapping with one
that calls `SetState` only when the native state differs, and the `TrackColor` mapping
with one that clears `OnTintColor` when no track color is set and calls MAUI's mapping
only when one is. On iOS the implicit `PlatformSwitchStyle` is not applied, so switches
keep the native colors.

**Verify removal.** Remove both `ModifyMapping` calls. Then:
- Build for iOS and run on an iOS 26 or later device.
- Toggle several switches on the Settings page, and confirm each animates once, keeps the
  native colors, and ends in the tapped state.

Checks:
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | still-needed | Issue open.
- 2026-12-22 | Microsoft.Maui.Controls 11.0.20 | unverified | Issue closed as completed. MAUI now sets the switch colors only when they change, and with Liquid Glass does not paint the track subview while the switch is on. The IsOn mapping still updates TrackColor and calls SetState. Needs an iOS 26 or later device test.

## WA-MAUI-0004: ControlsModalWrapper does not forward status bar visibility to its page

- Status: active
- Added: 2026-10-23 (from git history)
- GnollHack version: 3.30 (430)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 10.0.120
- Platforms: iOS
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackM/Platforms/iOS/StatusBarVisibility.cs` (`StatusBarVisibility.AddModalWrapperForwarding`); `win/win32/xpl/GnollHackM/Platforms/iOS/StatusBarVisibility.cs` (`StatusBarVisibility.ChildViewControllerForStatusBarHidden`)
- Remove when: ControlsModalWrapper overrides `ChildViewControllerForStatusBarHidden` in a Microsoft.Maui.Controls release GnollHack uses, and Verify removal passes.

**Symptom.** With view-controller-based status bar appearance, a modal page's
`PrefersStatusBarHidden` setting has no effect: the status bar shows or hides according
to the wrapper, not the page.

**Cause.** MAUI presents modal pages inside the internal `ControlsModalWrapper`, which
overrides `ChildViewControllerForStatusBarStyle` but not
`ChildViewControllerForStatusBarHidden`, so UIKit asks the wrapper rather than the page.
GnollHack depends on view-controller-based appearance because `UIApplication.StatusBarHidden`
has no effect on iOS 27; that part is an iOS limitation recorded in the iOS register.

**Workaround.** At registration, the wrapper class is looked up by name and
`childViewControllerForStatusBarHidden` is added to it with `class_addMethod`, returning
the wrapper's last child view controller. `class_addMethod` changes nothing if the class
already implements the selector.

**Verify removal.** Remove the `AddModalWrapperForwarding` call from
`StatusBarVisibility.Register`. Then:
- Build for iOS and run on an iOS 27 device.
- Open a modal page (for example Settings), toggle the status bar setting, and confirm
  the status bar hides and shows on the modal page and after closing it.

Checks:
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | still-needed | No upstream issue; ControlsModalWrapper.cs on main still lacks the override.

## WA-MAUI-0005: Done accessory leaves an empty band above the keyboard on iOS 27

- Status: active
- Added: 2026-10-23 (from git history)
- GnollHack version: 3.30 (430)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 10.0.120
- Platforms: iOS
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackM/Platforms/iOS/KeyboardDoneOverlay.cs` (`KeyboardDoneOverlay`); `win/win32/xpl/GnollHackM/MauiProgram.cs` (`CreateMauiApp`, `KeyboardDoneOverlay.Register` call)
- Remove when: MAUI's iOS Done accessory no longer adds empty height to the keyboard frame on iOS 27, and Verify removal passes.
- Related: WA-MAUI-0006, WA-MAUI-0007

**Symptom.** On iOS 27, a page padded above the keyboard while an Entry or Picker is being
edited shows an empty band between its content and the keyboard.

**Cause.** On iOS 26 and later, MAUI's `MauiDoneAccessoryView` is a 44-point transparent
strip holding a floating glass close button. As an input accessory view, iOS counts the
whole strip as part of the keyboard.

**Workaround.** On iOS 27 and later, Entry and Picker mappings remove MAUI's input
accessory view, and a glass close button of the same look is added to the app window,
floating just above the keyboard; it follows keyboard notifications and ends editing when
tapped (an Entry then gets no Completed event). Because MAUI's Picker applies the wheel's
row only from its Done action, `ApplyPickerWheel` applies it whenever editing ends.
`ButtonFrame` lets the scroll view keep the focused input clear of the button.

**Verify removal.** Remove the `KeyboardDoneOverlay.Register` call from `CreateMauiApp`
(on iOS 26 also see WA-MAUI-0006). Then:
- Build for iOS and run on an iOS 27 device.
- Edit an Entry and a Picker on pages padded above the keyboard, and confirm no empty band
  shows above the keyboard and the MAUI Done control is usable and applies the picker row.

Checks:
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | still-needed | No upstream issue; MauiDoneAccessoryView.cs unchanged on main since 10.0.120.

## WA-MAUI-0006: Glass Done button does not show in the iOS 26 compatibility design

- Status: active
- Added: 2026-10-23 (from git history)
- GnollHack version: 3.30 (430)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 10.0.120
- Platforms: iOS
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackM/Platforms/iOS/KeyboardDoneOverlay.cs` (`KeyboardDoneOverlay.Register`, `UseLegacyDoneAccessory` switch)
- Remove when: MAUI chooses the legacy Done toolbar when the app runs with UIDesignRequiresCompatibility, and Verify removal passes.
- Related: WA-MAUI-0005

**Symptom.** On iOS 26, where GnollHack runs with `UIDesignRequiresCompatibility`, Entry
and Picker show no Done control above the keyboard.

**Cause.** `MauiDoneAccessoryView` uses its floating glass close button whenever the OS
version is 26 or later, without checking whether the app runs in the compatibility
design, where that button does not show. The legacy Done toolbar does show.

**Workaround.** Below iOS 27, `Register` sets MAUI's
`Microsoft.Maui.Platform.iOS.UseLegacyDoneAccessory` AppContext switch to true, so MAUI
uses its legacy Done toolbar.

**Verify removal.** Remove the `AppContext.SetSwitch` call. Then:
- Build for iOS and run on an iOS 26 device.
- Edit an Entry and a Picker, and confirm a Done control shows and works.

Checks:
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | still-needed | No upstream issue; MauiDoneAccessoryView.cs unchanged on main since 10.0.120.

## WA-MAUI-0007: Focused input is not kept visible when the page shrinks above the keyboard

- Status: active
- Added: 2026-10-23 (from git history)
- GnollHack version: 3.30 (430)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 10.0.120
- Platforms: iOS
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-12-22
- Code: `win/win32/xpl/GnollHackM/Platforms/iOS/FocusKeepingScrollViewHandler.cs` (`FocusKeepingScrollViewHandler.FocusKeepingScrollView`); `win/win32/xpl/GnollHackM/MauiProgram.cs` (`CreateMauiApp`, `AddHandler<ScrollView, FocusKeepingScrollViewHandler>`)
- Remove when: MAUI keeps the focused input visible when a `SafeAreaEdges.All` page shrinks above the keyboard, and Verify removal passes.
- Related: WA-MAUI-0005

**Symptom.** On a `SafeAreaEdges.All` page, focusing an Entry or Picker low in a
ScrollView lets the keyboard or the picker wheel cover it.

**Cause.** MAUI shrinks such pages above the keyboard but does not scroll the ScrollView,
and UIKit scrolls a field into view only when it gains focus, before the shrink.
`MauiScrollView.ScrollRectToVisible` also does nothing while
`KeyboardAutoManagerScroll.IsKeyboardAutoScrollHandling` is set.

**Workaround.** A `ScrollViewHandler` subclass creates a `MauiScrollView` that, whenever
its height shrinks, finds the first responder and sets the content offset directly so the
input is visible, also above the floating close button of WA-MAUI-0005. Outside
edge-to-edge mode its `ScrollRectToVisible` uses the same offset logic. It is registered
for every `ScrollView` on iOS.

**Verify removal.** Remove the `AddHandler<ScrollView, FocusKeepingScrollViewHandler>`
registration. Then:
- Build for iOS and run on a device, with edge-to-edge off.
- On Settings, focus an Entry and a Picker near the bottom of the page, and confirm each
  stays visible above the keyboard or wheel.

Checks:
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | still-needed | No upstream issue; MauiScrollView.cs unchanged on main since 10.0.120.
- 2026-12-22 | Microsoft.Maui.Controls 11.0.20 | unverified | No upstream issue. dotnet/maui#40271 (11.0.20) clears IsKeyboardAutoScrollHandling when the safe area handles the keyboard, which removes one of the recorded causes. Whether the input now stays visible needs an iOS device test.

## WA-MAUI-0008: SafeAreaEdges.None does not make iOS pages edge-to-edge

- Status: active
- Added: 2026-07-14 (from git history)
- GnollHack version: 3.3 (396)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 10.0.51
- Platforms: iOS
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackX/GnollHackX/CustomContentPage.cs` (`CustomContentPage.OnAppearing`); `win/win32/xpl/GnollHackX/GnollHackX/CustomContentPage.cs` (`CustomContentPage.OnSizeAllocated`); `win/win32/xpl/GnollHackX/GnollHackX/CustomContentPage.cs` (`CustomContentPage.SetEdge2Edge`); `win/win32/xpl/GnollHackX/GnollHackX/CustomContentPage.cs` (`CustomContentPage.ApplyiOSEdge2Edge`)
- Remove when: Setting `SafeAreaEdges` to `None` alone extends main and modal pages under the notch and home indicator in a Microsoft.Maui.Controls release GnollHack uses, and Verify removal passes.

**Symptom.** With edge-to-edge on, pages still stop at the notch and home indicator on
iOS, even though `SafeAreaEdges` is `None`.

**Cause.** The `SafeAreaEdges` setting does not propagate to the iOS view controller
hierarchy, including the separate hierarchies of modal presentations.

**Workaround.** The MAUI property is still set. In addition, on iOS, negative
`AdditionalSafeAreaInsets` equal to the key window's safe area are applied to the root
view controller and its children, every presented view controller chain, and the page's
own view controller and its parents. They are re-applied on appearing and on size
changes, since rotation changes the insets.

**Verify removal.** Make `ApplyiOSEdge2Edge` return at once. Then:
- Build for iOS and run on a device with a notch or Dynamic Island.
- Turn edge-to-edge on, open the main page, a game, and a modal page, rotate the device,
  and confirm content extends under the notch and home indicator each time.

Checks:
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | unverified | No upstream issue found.

## WA-MAUI-0009: Span tap regions are offset from the rendered text on iOS

- Status: removed
- Added: 2026-08-02 (from git history)
- GnollHack version: 3.7 (405)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 10.0.51
- Platforms: iOS
- Upstream issue: https://github.com/dotnet/maui/issues/37013
- Upstream status when added: unreported
- Upstream status: released
- Fixed upstream in: 10.0.90 (per the reporter; fixing PR not identified)
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackX/GnollHackX/Controls/MessagePopupView.xaml.cs` (`MessagePopupView.ScheduleSpanPositionRecalculation`); `win/win32/xpl/GnollHackX/GnollHackX/Controls/MessagePopupView.xaml.cs` (`MessagePopupView.OnLabelSizeChangedForSpanRecalc`); `win/win32/xpl/GnollHackX/GnollHackX/Controls/MessagePopupView.xaml.cs` (`MessagePopupView.RecalculateSpanPositionsFromNative`)
- Remove when: Verify removal passes on the Microsoft.Maui.Controls version GnollHack uses.
- Removed: 2026-10-23, 3.31 (431)

**Symptom.** Tapping a link span in a message popup misses: the tap regions are offset
from the visible text, increasingly toward the bottom of longer texts.

**Cause.** MAUI computes span regions in `Label.ArrangeOverride`, before the `UILabel`
bounds are final, and with a TextKit 1 layout that differs from the TextKit 2 layout
`UILabel` renders with. The issue was filed after this workaround and closed by the
reporter after 10.0.90 was found to work, so the workaround is probably obsolete.

**Workaround.** After each formatted message, the next `SizeChanged` of the label defers
to the next run loop iteration and recomputes each span's `ISpatialElement.Region` from
the native `UILabel`'s attributed text and bounds, falling back to the MAUI size.

**Verify removal.** Make `ScheduleSpanPositionRecalculation` do nothing. Then:
- Build for iOS and run on a device.
- Open message popups with several link spans, including one near the end of a long
  text, and confirm every link opens when tapped.

Checks:
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | unverified | Issue closed as completed by the reporter, fixed in 10.0.90. Probably obsolete.
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | removed | Span region recalculation removed: fixed in 10.0.90 per the reporter, and iOS span hit-testing was fixed again by PRs 34640 (10.0.80) and 36564 (10.0.110). Builds pass; device-tested on iOS by the user, works without the workaround.

## WA-MAUI-0010: FormattedText spans do not inherit the Label's font on iOS

- Status: removed
- Added: 2026-07-11 (from git history)
- GnollHack version: 3.1 (393)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 10.0.51
- Platforms: iOS
- Upstream issue: https://github.com/dotnet/maui/issues/36520
- Upstream status when added: unreported
- Upstream status: released
- Fixed upstream in: 10.0.60 (per the reporter; fixing PR not identified)
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackX/GnollHackX/Pages/MainScreen/SettingsPage.xaml.cs` (`SettingsPage.SetupSettingLabels`); `win/win32/xpl/GnollHackX/GnollHackX/UIUtils.cs` (`UIUtils.SetMarkdownText`)
- Remove when: Verify removal passes on the Microsoft.Maui.Controls version GnollHack uses.
- Removed: 2026-10-23, 3.31 (431)

**Symptom.** In setting description popups, the plain text runs between formatted runs
appear in a different font than the label's own font on iOS.

**Cause.** Spans without their own `FontFamily` do not inherit the parent Label's font
family on iOS and fall back to the system font. The issue was filed after this workaround
and closed by the reporter as already fixed for iOS in 10.0.60, so the workaround is
probably obsolete.

**Workaround.** `SetMarkdownText` takes a base font family and sets it on every plain
span. The settings page passes the font family of the tapped setting label.

**Verify removal.** In `SetMarkdownText`, create the plain spans without `FontFamily`.
Then:
- Build for iOS and run on a device.
- Tap several setting labels on the Settings page, and confirm the popup's plain text uses
  the tapped label's font.

Checks:
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | unverified | Issue closed as completed by the reporter, fixed in 10.0.60. Probably obsolete.
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | removed | baseFontFamily removed from SetMarkdownText and its callers: at 10.0.120 iOS spans resolve their font through GetEffectiveFont with label.ToFont() as the default, and PR 34110 (10.0.60) fixed span font inheritance. Builds pass; device-tested on iOS by the user, works without the workaround.

## WA-MAUI-0011: WebView Navigated event is not raised on iOS

- Status: active
- Added: 2024-05-26 (from git history)
- GnollHack version: 1.0 (1)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: unknown
- Platforms: iOS
- Upstream issue: none
- Upstream status when added: unknown
- Upstream status: unreported
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackX/GnollHackX/Pages/Game/GameMenuPage.xaml.cs` (`GameMenuPage.OpenWikiPage`)
- Remove when: WikiPage's navigation buttons work with the MAUI WebView on iOS, and Verify removal passes.

**Symptom.** In the in-app wiki page, the back and forward navigation buttons stay
disabled on iOS.

**Cause.** The WebView's `Navigated` event does not fire on iOS, and the wiki page enables
its navigation buttons from that event. This was observed with the .NET 9 preview
workload; whether MAUI 10 still behaves so is unknown (`OverseerPage` relies on MAUI's
iOS navigation delegate routing these events).

**Workaround.** On iOS the wiki opens with `GHApp.OpenBrowser` instead of `WikiPage`, unless Use
Controller is on and a controller has been seen in the session. The system browser takes no
controller input, so with a controller the wiki opens `WikiPage`, which the controller browses as
on Android and the desktop builds. That path relies on the `Navigated` event this workaround avoids.

**Verify removal.** In `OpenWikiPage`, drop the `GHApp.IsiOS` clause, with its controller test,
from the browser condition. Then:
- Build for iOS and run on a device.
- With no controller connected, open the wiki from the game menu by touch, follow two links, and
  confirm the back and forward buttons enable and work.

Checks:
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | unverified | No upstream issue found. Possibly obsolete.

## WA-MAUI-0012: WindowInsets padding is applied despite SafeAreaEdges None on Android 15

- Status: active
- Added: 2026-07-14 (from git history)
- GnollHack version: 3.3 (396)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 10.0.71
- Platforms: Android
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-12-17
- Code: `win/win32/xpl/GnollHackM/Platforms/Android/MainActivity.cs` (`MainActivity.OnCreate`); `win/win32/xpl/GnollHackM/Platforms/Android/MainActivity.cs` (`MainActivity.BypassInsetsListener`); `win/win32/xpl/GnollHackM/MauiProgram.cs` (`ApplyDialogWindowSystemBars`); `win/win32/xpl/GnollHackM/MauiProgram.cs` (`BypassInsetsListener`)
- Remove when: With `SafeAreaEdges="None"` alone, main and modal pages extend under the cutout and system bars on Android 15 and later in a Microsoft.Maui.Controls release GnollHack uses, and Verify removal passes.
- Related: WA-MAUI-0008, WA-MAUI-0013

**Symptom.** With edge-to-edge on, pages on Android 15 and later stay padded away from the
display cutout and system bars. On Android 11 to 14, where `MainActivity.ApplyEdgeToEdgeCutoutMode`
sets each edge-to-edge window's cutout mode to `ALWAYS`, the windows receive the cutout inset
too, and pages stay padded away from it in the same way.

**Cause.** MAUI applies the WindowInsets as padding on the root view even when the page's
`SafeAreaEdges` is `None`.

**Workaround.** When edge-to-edge is on, an `IOnApplyWindowInsetsListener` on the activity's
`DecorView`, and on the `DecorView` of each modal DialogFragment window, sets the padding
to zero and returns consumed insets so MAUI does not add the padding back. The listener
class exists twice, as a private class in `MainActivity` and as a public class in
`MauiProgram.cs`.

**Verify removal.** Remove the three `SetOnApplyWindowInsetsListener` calls. Then:
- Build for Android and run on an Android 15 or later device with a display cutout.
- Turn edge-to-edge on, restart, open the main page, a game and a modal page (Settings),
  and confirm content extends under the cutout and system bars each time.

Checks:
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | unverified | No upstream issue found.
- 2026-12-17 | Android 14 emulator (pixel_7 API 34), Microsoft.Maui.Controls 11.0.20 | unverified | Scope extended to Android 11-14 with Edge to Edge on; see follow-up B of rounded_screen_corners.

## WA-MAUI-0013: Modal pages on Android lose the activity's immersive mode and key handling

- Status: active
- Added: 2024-10-10 (from git history)
- GnollHack version: 2.14 (214)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: unknown (.NET 9 workload, `$(MauiVersion)`)
- Platforms: Android
- Upstream issue: none
- Upstream status when added: unknown
- Upstream status: unreported
- Last checked: 2026-12-13
- Code: `win/win32/xpl/GnollHackM/MauiProgram.cs` (`CreateMauiApp`, Android `OnCreate` registering `MyFragmentLifecycleCallbacks`, which calls `GHAndroidWindowCallback.Install`); `win/win32/xpl/GnollHackM/MauiProgram.cs` (`MyFragmentLifecycleCallbacks`); `win/win32/xpl/GnollHackM/MauiProgram.cs` (`ApplyDialogWindowSystemBars`); `win/win32/xpl/GnollHackM/MauiProgram.cs` (`AndroidDialogKeyPress`); `win/win32/xpl/GnollHackM/Platforms/Android/GHAndroidWindowCallback.cs` (`GHAndroidWindowCallback`)
- Remove when: MAUI's modal DialogFragment windows follow the activity's system bar visibility and pass key, joystick motion and touch events to the activity in a Microsoft.Maui.Controls release GnollHack uses, and Verify removal passes.
- Related: WA-MAUI-0012

**Symptom.** While a modal page is shown, the status and navigation bars reappear, and
hardware keyboard keys do not reach the game's key handling.

**Cause.** Since .NET 9, MAUI shows modal pages in a DialogFragment. The dialog has its own
Window, which does not inherit the activity's immersive system bar settings, and key
events go to the dialog instead of the activity. So do the game controller's joystick
motion events and the touch events, which never reach `Dialog.KeyPress`: it sees key events
only.

**Workaround.** A fragment lifecycle callback, registered on each activity's fragment
manager, runs on every start and stop of a DialogFragment. While the fragment is added, it
hides the system bars of the dialog's window (WindowInsetsController on API 30 and later,
the legacy immersive flags below) and subscribes `AndroidDialogKeyPress`, which passes key
presses to `PlatformService.HandleOnKeyDown`; it unsubscribes when the fragment is removed.
It also hides the bars when the fragment's view is created, before `DialogFragment.onStart`
shows the dialog, so that on Android 12 and later, and with the legacy flags on Android 8 to
10, the window is added already requesting hidden bars. Hiding them only after the show let
the bars appear for a moment and resized the activity's window and the dialog's window twice,
which made the page's slide-in stutter on a Galaxy A52s. With edge-to-edge on, the same
point also sets the dialog window's cutout mode (`MainActivity.ApplyEdgeToEdgeCutoutMode`),
which is not part of this workaround. The started callback also calls
`GHAndroidWindowCallback.Install`, which wraps the dialog window's callback
once, so the window's key, generic motion and touch events go to `GHAndroidGamepad` as the
activity's do; the events the gamepad does not consume continue to the dialog, and its key
events to `AndroidDialogKeyPress`.

**Verify removal.** Remove the `RegisterFragmentLifecycleCallbacks` call. Then:
- Build for Android and run on a device with a hardware keyboard, with the navigation bar
  hidden.
- Open a modal page (Settings, the game menu), and confirm the system bars stay hidden and
  keyboard keys (Esc, letters) work on the modal page.
- With a controller connected, open Settings and move through it with the D-pad and the
  left stick.
- Keep the `ApplyEdgeToEdgeCutoutMode` call for the dialog windows, or move it to another
  point before the dialog is shown.

Checks:
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | unverified | No upstream issue found.
- 2026-11-17 | Microsoft.Maui.Controls 11.0.10 | unverified | Extended to the game controller's key and joystick motion events and to touch events through `GHAndroidWindowCallback`; not tested on a device until runbook check M1 passes.
- 2026-12-13 | Microsoft.Maui.Controls 11.0.20 | unverified | Bars also hidden before the dialog is shown; not tested on a device until runbook check M1 of android_menu_page_stutter passes.

## WA-MAUI-0014: Fill-aligned ScrollView measures at the full constraint on Android

- Status: active
- Added: 2026-10-02 (from git history)
- GnollHack version: 3.21 (421)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 10.0.110
- Platforms: Android
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-12-22
- Code: `win/win32/xpl/GnollHackX/GnollHackX/ConsistentScrollView.cs` (`ConsistentScrollViewHandler`); `win/win32/xpl/GnollHackM/MauiProgram.cs` (`CreateMauiApp`, `AddHandler(typeof(ConsistentScrollView), typeof(ConsistentScrollViewHandler))`)
- Remove when: MAUI's Android ScrollViewHandler measures a Fill-aligned ScrollView to its content like iOS and Windows in a Microsoft.Maui.Controls release GnollHack uses, and Verify removal passes.

**Symptom.** A ScrollView with Fill alignment takes the whole available height on Android
even when its content is short, while on iOS and Windows it sizes to its content.

**Cause.** The stock Android ScrollViewHandler measures a Fill-aligned ScrollView at the
full constraint instead of measuring its content.

**Workaround.** `ConsistentScrollView` gets its own Android handler. `GetDesiredSize`
measures the platform view with a copy of MAUI's internal
`ContextExtensions.CreateMeasureSpec`, so it sizes to content up to the constraint, and
`PlatformArrange` re-measures at the final frame so `FillViewport` still stretches short
content.

**Verify removal.** Remove the `AddHandler` registration for `ConsistentScrollView`. Then:
- Build for Android and run on a device.
- Open the game menu, whose list is a `ConsistentScrollView`, in portrait and landscape,
  and confirm the menu sizes to its items as on Windows.

Checks:
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | unverified | No upstream issue found.
- 2026-12-22 | Microsoft.Maui.Controls 11.0.20 | still-needed | GetDesiredSize at 11.0.20 still measures a Fill-aligned ScrollView at the full constraint. dotnet/maui#41582, in candidate/11.0.1xx-sr3, not released, changes this only for a vertical ScrollView in a bottom-aligned Grid without a minimum height.

## WA-MAUI-0015: ScrollView misbehaves with enabled entries when the Settings page opens on Android

- Status: active
- Added: 2024-11-13 (from git history)
- GnollHack version: 2.14 (214)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: unknown (.NET 9 GA workload, `$(MauiVersion)`)
- Platforms: Android
- Upstream issue: none
- Upstream status when added: unknown
- Upstream status: unreported
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackX/GnollHackX/Pages/MainScreen/SettingsPage.xaml.cs` (`SettingsPage` constructor, `PostXlogUserNameEntry` and `PostXlogPasswordEntry` disabled by a timer)
- Remove when: The Settings page opens correctly on Android with both entries enabled from the start, and Verify removal passes.

**Symptom.** The source names only "ScrollView bug in .NET MAUI 9.0 GA". The code keeps the
server account name and password entries disabled for the first 0.5 seconds after the
Settings page is created, which points at the ScrollView reacting to these entries (for
example scrolling to them) while the page opens.

**Cause.** Not recorded beyond the comment. The workaround dates from the .NET 9 GA
workload and may be obsolete on MAUI 10.

**Workaround.** On MAUI Android, the constructor disables both entries and re-enables them
from a one-shot 0.5-second dispatcher timer.

**Verify removal.** Remove the `#if GNH_MAUI && ANDROID` block that disables the entries.
Then:
- Build for Android and run on a device.
- Open Settings several times from the main menu and from the game menu, and confirm the
  page opens at the top without jumping, and both entries can be edited.

Checks:
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | unverified | No upstream issue found. Possibly obsolete.

## WA-MAUI-0016: Framework teardown raises ObjectDisposedException on Android

- Status: active
- Added: 2026-06-26 (from git history)
- GnollHack version: 2.143 (385)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 10.0.51
- Platforms: Android
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-12-27
- Code: `win/win32/xpl/GnollHackM/Platforms/Android/FrameworkObjectDisposedFilter.cs` (`FrameworkObjectDisposedFilter`); `win/win32/xpl/GnollHackM/Platforms/Android/MainApplication.cs` (`MainApplication` constructor, `UnhandledExceptionRaiser` handler); `win/win32/xpl/GnollHackM/Platforms/Android/MainActivity.cs` (`MainActivity.OnDestroy`); `win/win32/xpl/GnollHackM/MauiProgram.cs` (`CreateMauiApp`, Android `SetBeforeSend` filter)
- Remove when: No "Handled framework ObjectDisposedException" warnings reach Sentry from a release built with a Microsoft.Maui.Controls version that fixes the teardown, and Verify removal passes.

**Symptom.** Since .NET 10, an ObjectDisposedException is thrown during Android activity
and view teardown from MAUI code, and reaches the app as an unhandled exception or from
`base.OnDestroy`, crashing the app or reporting an error to Sentry.

**Cause.** MAUI accesses Java peers that have already been disposed while the activity or
its views are being torn down. The nearest frame outside the Java interop plumbing, the
Android bindings and the base class library belongs to `Microsoft.Maui`.

**Workaround.** `FrameworkObjectDisposedFilter` classifies an ObjectDisposedException,
unwrapping transparent wrappers, as framework teardown by that nearest frame. Such an
exception is marked handled in `AndroidEnvironment.UnhandledExceptionRaiser`, caught
around `base.OnDestroy`, and turned into a Sentry warning in `BeforeSend`. The raiser
handler and the `OnDestroy` catch send that warning themselves: .NET for Android stops at
the first raiser handler that sets `Handled`, so Sentry's own handler, and with it
`BeforeSend`, does not run for an exception handled there. Every other
ObjectDisposedException is still reported as an error.

**Verify removal.** Keep the filter and check Sentry first: while releases keep sending
"Handled framework ObjectDisposedException" warnings, the workaround is needed. Then remove
the four tagged sites, and:
- Build for Android Release and run on a device.
- Close the app from the main menu and from a game, background and resume it repeatedly,
  and rotate on several pages, and confirm no crash and no ObjectDisposedException error
  reaches Sentry.

Checks:
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | unverified | No upstream issue found.
- 2026-12-22 | Microsoft.Maui.Controls 11.0.20 | unverified | Sentry has no "Handled framework ObjectDisposedException" warning in the last 90 days, on any release. The workaround was not disabled.
- 2026-12-27 | Microsoft.Maui.Controls 11.0.20 | unverified | The earlier absence of warnings proves nothing: until this date an exception that the raiser handler marked handled was not reported at all, because Sentry's handler never ran for it. The handler now sends the warning itself. The workaround was not disabled.

## WA-MAUI-0017: Finishing the activity leaves MAUI in an unstable state on Android

- Status: active
- Added: 2026-01-23 (from git history)
- GnollHack version: 2.96 (332)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 9.0.120
- Platforms: Android
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackX/GnollHackX.Android/PlatformServiceAndroid.cs` (`PlatformServiceAndroid.CloseApplication`)
- Remove when: Closing the app with `FinishAffinity` and `Finish`, or with `Application.Quit`, leaves no unstable state on the next launch in a Microsoft.Maui.Controls release GnollHack uses, and Verify removal passes.

**Symptom.** After the app is closed by finishing its activities, the process keeps
running and MAUI is left in an unstable state.

**Cause.** Not established. The source says only that `FinishAffinity` "seems to leave MAUI
in an unstable state"; finishing the activities does not end the process, so MAUI's
process-wide application state survives into the next launch.

**Workaround.** On MAUI, `CloseApplication` kills its own process with
`Process.KillProcess`, then calls `JavaSystem.Exit(0)` in case that failed, and calls
`Application.Quit` only if both failed. The Xamarin build still uses `FinishAffinity` and
`Finish`.

**Verify removal.** Replace the kill and exit calls with
`Platform.CurrentActivity.FinishAffinity()` and `Finish()`. Then:
- Build for Android and run on a device.
- Exit from the main menu, relaunch from the launcher and from recent apps, start and
  save a game, and confirm the app starts cleanly each time with no errors in Sentry or
  the app log.

Checks:
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | unverified | No upstream issue found.

## WA-MAUI-0018: Modal page has a 32-pixel title bar gap in full-screen mode on Windows

- Status: removed
- Added: 2026-06-20 (from git history)
- GnollHack version: 2.140 (381)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 10.0.71
- Platforms: Windows (MAUI)
- Upstream issue: https://github.com/dotnet/maui/issues/36040
- Upstream status when added: reported
- Upstream status: released
- Fixed upstream in: 10.0.110 (https://github.com/dotnet/maui/pull/36209)
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackX/GnollHackX/CustomModalPage.cs` (`CustomModalPage.OnAppearing`); `win/win32/xpl/GnollHackX/GnollHackX/CustomModalPage.cs` (`CustomModalPage.FixModalTitleBarGap`)
- Remove when: Verify removal passes on the Microsoft.Maui.Controls version GnollHack uses.
- Removed: 2026-10-23, 3.31 (431)

**Symptom.** In full-screen mode, a modal page starts 32 pixels below the top of the
window, and the strip above it is an unclickable non-client area.

**Cause.** When pushing a modal, MAUI's Windows `ModalNavigationManager` re-enabled the
title bar reservation on the modal's navigation root even though the window used the
full-screen presenter. Fixed by PR 36209, released in 10.0.110, which GnollHack's
Microsoft.Maui.Controls 10.0.120 contains, so the workaround is probably obsolete.

**Workaround.** Modal pages derive from `CustomModalPage`. Outside windowed mode,
`OnAppearing` dispatches `FixModalTitleBarGap`, which gets the modal's scoped
`NavigationRootManager` and calls its internal `SetTitleBarVisibility(false)` by
reflection, collapsing the title bar and its margin.

**Verify removal.** Make `FixModalTitleBarGap` return at once. Then:
- Build for Windows and run in full-screen mode (windowed mode off).
- Open several modal pages (Settings, About, the game menu), and confirm each fills the
  window from the top and its top strip is clickable.

Checks:
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | unverified | Fix released in 10.0.110. Probably obsolete.
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | removed | OnAppearing override and FixModalTitleBarGap removed: at 10.0.120 ModalNavigationManager.Windows hides the title bar for the FullScreen presenter on push and on AppWindow.Changed (PR 36209), the presenter GnollHack uses outside windowed mode. Builds pass; device-tested on Windows by the user, works without the workaround.

## WA-MAUI-0019: Re-entrant window activation throws "already activated" or "already deactivated"

- Status: active
- Added: 2026-05-20 (from git history)
- GnollHack version: 2.128 (369)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 9.0.120
- Platforms: iOS, Windows (MAUI)
- Upstream issue: https://github.com/dotnet/maui/issues/31315, https://github.com/dotnet/maui/issues/39428
- Upstream status when added: reported
- Upstream status: fixed-unreleased
- Fixed upstream in: https://github.com/dotnet/maui/pull/41870 (Windows only)
- Last checked: 2026-12-22
- Code: `win/win32/xpl/GnollHackM/Platforms/Windows/App.xaml.cs` (`App` constructor, `UnhandledException` handler); `win/win32/xpl/GnollHackM/MauiProgram.cs` (`CreateMauiApp`, iOS `SetBeforeSend` activation filter); `win/win32/xpl/GnollHackM/MauiProgram.cs` (`CreateMauiApp`, Windows `SetBeforeSend` activation filter); `win/win32/xpl/GnollHackM/MauiProgram.cs` (`KeyboardHook.ShouldHandleKeys`); `win/win32/xpl/GnollHackX/GnollHackX/GHApp.Platform.cs` (`GHApp.CompleteWindowsResume`)
- Remove when: GnollHack uses a Microsoft.Maui.Controls release containing dotnet/maui#41870, and Verify removal passes. The iOS `BeforeSend` filter stays until iOS is fixed too.
- Related: WA-MAUI-0043, GNOLLHACK-GK, GNOLLHACK-FA, GNOLLHACK-FB, GNOLLHACK-FD, GNOLLHACK-FP

**Symptom.** Switching apps occasionally throws an InvalidOperationException "Window was
already activated" or "already deactivated" from MAUI's window lifecycle, which crashes
the app on Windows and skips GnollHack's activation handlers, leaving its focus state
stale.

**Cause.** MAUI's window state machine throws when an activation or deactivation arrives
while it believes the window is already in that state. On Windows, a WM_ACTIVATE that
arrives re-entrantly, while a synchronous call inside the resume handler dispatches window
messages, desyncs MAUI's two activation flags.

**Workaround.** The exception is marked handled in WinUI's `UnhandledException` on
Windows, and `BeforeSend` turns it into a Sentry warning on iOS and Windows, with the
activation state attached on Windows. On Windows, the resume work that dispatches window
messages (battery, connectivity and account checks, restoring the presenter) runs from
the dispatcher after MAUI's activation sequence in `CompleteWindowsResume`, and the
keyboard hook checks the foreground window directly instead of trusting the
lifecycle-driven `WindowFocused` flag.

**Verify removal.** Check Sentry first: while "Handled InvalidOperationException ... already
activated" or "already deactivated" warnings keep arriving, the workaround is needed. Then
remove the `UnhandledException` handler and both `BeforeSend` filters, and:
- Build for Windows and iOS and run on each.
- Switch apps rapidly many times, including with Alt+Tab during the resume, and confirm no
  exception is thrown and keys reach the game after each return.

Checks:
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | still-needed | Issue open.
- 2026-12-22 | Microsoft.Maui.Controls 11.0.20 | still-needed | dotnet/maui#41870 queues activation events that arrive while another is processed; it is in candidate/11.0.1xx-sr3, not released, and changes MauiWinUIWindow only, so iOS is not covered. Both issues are open. Newest Sentry warnings in the last 90 days are from releases 3.26 and earlier.

## WA-MAUI-0020: WebViewHandler dereferences a null CoreWebView2 when WebView2 fails to initialize

- Status: active
- Added: 2026-09-14 (from git history)
- GnollHack version: 3.16 (416)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 10.0.101
- Platforms: Windows (MAUI)
- Upstream issue: https://github.com/dotnet/maui/issues/38527
- Upstream status when added: reported
- Upstream status: released
- Fixed upstream in: 10.0.120 (https://github.com/dotnet/maui/pull/38569)
- Last checked: 2026-12-22
- Code: `win/win32/xpl/GnollHackX/GnollHackX/Pages/MainScreen/DisplayFilePage.xaml.cs` (`DisplayFilePage.ReadFile`, `_pendingHtmlSource`); `win/win32/xpl/GnollHackX/GnollHackX/Pages/MainScreen/DisplayFilePage.xaml.cs` (`DisplayFilePage.DisplayWebView_Loaded`)
- Remove when: MAUI guards the WebView2 initialization in `MauiWebView.LoadHtml` in a Microsoft.Maui.Controls release GnollHack uses, and Verify removal passes.

**Symptom.** On a computer where WebView2 cannot initialize, opening an HTML file (such as
a dumplog) crashes the app with a NullReferenceException.

**Cause.** MAUI's Windows `WebViewHandler` handled `CoreWebView2Initialized` by subscribing
to `sender.CoreWebView2` events without checking the exception or a null core. Fixed by
PR 38569, released in 10.0.120, which GnollHack uses. That fix guards only the
initialization callback: at 10.0.120, `MauiWebView.LoadHtml` is `async void` and awaits
`EnsureCoreWebView2Async` without a try/catch, so an HTML source assigned to a WebView
whose WebView2 cannot start still throws, now from `LoadHtml`, and crashes the app.

**Workaround.** On MAUI Windows, `ReadFile` holds the HTML source back. When the WebView is
loaded, `DisplayWebView_Loaded` awaits `EnsureCoreWebView2Async` and assigns the source
only if that succeeded; otherwise it shows an error text instead of the WebView.

**Verify removal.** Assign the HTML source directly in `ReadFile` and remove the `Loaded`
handler. Then:
- Build for Windows.
- Run with WebView2 initialization failing (for example `WEBVIEW2_BROWSER_EXECUTABLE_FOLDER`
  set to an empty folder), open a dumplog, and confirm the app does not crash.

Checks:
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | unverified | Fix released in 10.0.120, which GnollHack uses. Probably obsolete.
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | still-needed | PR 38569 guards only OnCoreWebView2Initialized; MauiWebView.LoadHtml (async void) still awaits EnsureCoreWebView2Async unguarded at 10.0.120, and GnollHack's UnhandledException handler does not mark that exception handled. Source reading, not a device run.
- 2026-12-22 | Microsoft.Maui.Controls 11.0.20 | still-needed | MauiWebView.LoadHtml still awaits EnsureCoreWebView2Async without a try/catch. candidate/11.0.1xx-sr3 adds a check for a null CoreWebView2 after the await, which does not catch an exception from it. Source reading.

## WA-MAUI-0021: MauiFont fonts are unreliable on Android and Windows

- Status: active
- Added: 2024-07-07 (from git history)
- GnollHack version: 2.0 (200)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: unknown (.NET 9 preview workload, `$(MauiVersion)`)
- Platforms: Android, Windows (MAUI)
- Upstream issue: none
- Upstream status when added: unknown
- Upstream status: unreported
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackM/GnollHackM.csproj` (`MauiAsset` items for `Resources\Fonts` on Android and Windows)
- Remove when: Custom fonts declared as `MauiFont` load on Android and Windows in a Microsoft.Maui.Controls release GnollHack uses, and Verify removal passes.
- Related: WA-MAUI-0022

**Symptom.** Custom fonts declared as `MauiFont` items were missing on Android, and later
on Windows.

**Cause.** Not recorded beyond "MauiFont has been unreliable on Android and Windows". The
Android change was called a temporary fix (2024-07-07), and Windows followed on
2024-07-17.

**Workaround.** On Android and Windows the font files are copied as `MauiAsset` items with
their file names as logical names, and the fonts registered in `ConfigureFonts` load
from there.
iOS and Mac Catalyst still use `MauiFont`.

**Verify removal.** Replace the two `MauiAsset` font items with `MauiFont` items. Then:
- Build for Android and Windows, from a clean `obj` directory, and run each.
- Open the main menu, a game and the Settings page, and confirm every custom font
  (Diablo, Immortal, Underwood, DejaVu Sans Mono, Lato) renders.

Checks:
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | unverified | No upstream issue found.

## WA-MAUI-0022: First use of a custom font sometimes fails on Windows

- Status: active
- Added: 2026-03-25 (from git history)
- GnollHack version: 2.117 (355)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 9.0.120
- Platforms: Windows (MAUI)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackX/GnollHackX/GHApp.Fonts.cs` (`GHApp.InitBaseFontsViaGrid`); `win/win32/xpl/GnollHackX/GnollHackX/MainPage.xaml.cs` (`MainPage.StartUpTasks`, `InitBaseFontsViaGrid` call)
- Remove when: Custom fonts load on first use on Windows without COM re-entrancy problems in a Microsoft.Maui.Controls release GnollHack uses, and Verify removal passes.
- Related: WA-MAUI-0021

**Symptom.** On Windows, a custom font used for the first time later in the session
sometimes fails to load, and the source ties this to COM re-entrancy issues.

**Cause.** Not established beyond the comments: MAUI's Windows font loading, done lazily on
first use of a font family, "seems to sometimes fail" and is involved in COM re-entrancy
problems.

**Workaround.** During start-up on Windows, `InitBaseFontsViaGrid` adds an invisible Label
for each base font family to the main page's root grid, waits for its handler (at most 84
ms) and removes it, so each font is loaded early, one at a time.

**Verify removal.** Remove the `InitBaseFontsViaGrid` call from `StartUpTasks`. Then:
- Build for Windows and run several cold starts.
- Open the main menu, start a game and open menus and popups that use Diablo, Immortal,
  Underwood, Lato and DejaVu Sans Mono, and confirm every font renders and no COM or
  re-entrancy exception appears in the app log or Sentry.

Checks:
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | unverified | No upstream issue found.

## WA-MAUI-0023: Replacing FormattedText leaves old span highlights on Windows

- Status: removed
- Added: 2026-07-11 (from git history)
- GnollHack version: 3.1 (393)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 10.0.71
- Platforms: Windows (MAUI)
- Upstream issue: https://github.com/dotnet/maui/issues/36519
- Upstream status when added: unreported
- Upstream status: released
- Fixed upstream in: 10.0.110 (https://github.com/dotnet/maui/pull/36608)
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackX/GnollHackX/UIUtils.cs` (`UIUtils.SetMarkdownText`, `label.Text = ""` before the new FormattedText)
- Remove when: Verify removal passes on the Microsoft.Maui.Controls version GnollHack uses.
- Removed: 2026-10-23, 3.31 (431)

**Symptom.** On Windows, setting a Label's `FormattedText` again leaves the previous spans'
background and text colors in place, overlapping the new text.

**Cause.** MAUI's Windows `FormattedStringExtensions.UpdateInlines` cleared the TextBlock's
`Inlines` but not its `TextHighlighters`, which only the plain-text path cleared. The
issue was filed a few hours after this workaround, and the fix (PR 36608) is released in
10.0.110, which GnollHack's 10.0.120 contains, so the workaround is probably obsolete.

**Workaround.** `SetMarkdownText` sets `label.Text` to an empty string, which clears the
highlighters, before assigning the new FormattedText.

**Verify removal.** Remove the `label.Text = ""` line before the FormattedString is built.
Then:
- Build for Windows.
- On the Settings page, tap several setting labels with formatted descriptions in a row,
  and confirm each popup shows only its own formatting.

Checks:
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | unverified | Fix released in 10.0.110. Probably obsolete.
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | removed | label.Text = "" removed from SetMarkdownText: at 10.0.120 the Windows UpdateInlines clears TextHighlighters together with Inlines (PR 36608). Builds pass; device-tested on Windows by the user, works without the workaround.

## WA-MAUI-0024: OnPlatformMessage costs an allocation for every window message on Windows

- Status: active
- Added: 2026-10-20 (from git history)
- GnollHack version: 3.28 (428)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 10.0.110
- Platforms: Windows (MAUI)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackM/Platforms/Windows/EnvironmentStateWindows.cs` (`EnvironmentStateWindows`)
- Remove when: A registered `WindowsLifecycle.OnPlatformMessage` handler no longer allocates per window message in a Microsoft.Maui.Controls release GnollHack uses, and Verify removal passes.

**Symptom.** Registering MAUI's Windows `OnPlatformMessage` lifecycle event, the only MAUI
way to see the window's messages, slowed the app down severely, as the team observed.

**Cause.** `MauiWinUIWindow` raises `OnPlatformMessage` from its window procedure for every
message, through a lifecycle-event lookup and a capturing lambda, and allocates a
`WindowsPlatformMessageEventArgs` per message for each registered handler.

**Workaround.** GnollHack registers no `OnPlatformMessage` handler. `EnvironmentStateWindows`
collects the console display state and suspend and resume through powrprof
`DEVICE_NOTIFY_CALLBACK` callbacks, the session lock by polling
`WTSQuerySessionInformation` on window activation, deactivation (and 2 s after it),
visibility and display-state changes, at heavy diagnostics spots, and once a minute
outside a game, and window visibility from the window's `VisibilityChanged`
event, instead of from `WM_POWERBROADCAST` and `WM_WTSSESSION_CHANGE`.

**Verify removal.** In a test build, register an `OnPlatformMessage` handler that only
reads the message ID. Then:
- Build for Windows Release and run with the frame time profiler on.
- Move the mouse continuously over the map during play and in menus, and confirm the
  frame time, allocation rate and GC counts match a build without the handler.

Checks:
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | unverified | No upstream issue found; MauiWinUIWindow on main still raises the event per message.

## WA-MAUI-0025: Entry cannot be placed directly in a Frame in some MAUI versions

- Status: active
- Added: 2024-06-30 (from git history)
- GnollHack version: 2.0 (201)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: unknown (.NET 9 preview workload, `$(MauiVersion)`)
- Platforms: all
- Upstream issue: none
- Upstream status when added: unknown
- Upstream status: unreported
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackX/GnollHackX/Pages/Game/GamePage.xaml` (`MessageFilterFrame`, `StackLayout` around `MessageFilterEntry`)
- Remove when: An Entry placed directly as a Frame's content works on every platform in a Microsoft.Maui.Controls release GnollHack uses, and Verify removal passes.

**Symptom.** Per the source, "some versions of MAUI do not support placing Entrys in
Frames"; the failure mode is not recorded.

**Cause.** Unknown. `Frame` is obsolete in MAUI 9 and later in favor of `Border`.

**Workaround.** The message filter Entry is wrapped in a StackLayout inside its Frame.

**Verify removal.** Make `MessageFilterEntry` the Frame's direct content in the
`GnollHackX` XAML, and run `makedefsdroid` to regenerate the MAUI XAML. Then:
- Build for Android, iOS and Windows.
- In a game, open the message history filter, type a search, and confirm the Entry shows,
  takes focus and filters the messages on each platform.

Checks:
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | unverified | No upstream issue found.

## WA-MAUI-0026: Design-time builds corrupt the Resizetizer cache during Publish

- Status: active
- Added: 2026-08-22 (from git history)
- GnollHack version: 3.11 (411)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls, Microsoft.Maui.Resizetizer
- Defective version: Microsoft.Maui.Controls 10.0.100 (10.0.51 for iOS)
- Platforms: all
- Upstream issue: https://github.com/dotnet/maui/issues/37748
- Upstream status when added: unreported
- Upstream status: fixed-unreleased
- Fixed upstream in: https://github.com/dotnet/maui/pull/41985
- Last checked: 2026-12-22
- Code: `win/win32/xpl/GnollHackM/GnollHackM.csproj` (`PropertyGroup` with `Condition="'$(DesignTimeBuild)' == 'true'"`)
- Remove when: dotnet/maui#37748 is fixed in a Microsoft.Maui.Controls release GnollHack uses, and Verify removal passes.

**Symptom.** Builds and publishes from Visual Studio fail at random in the image, splash
screen and font processing steps, or package stale generated resources.

**Cause.** The Resizetizer targets have no guard against `$(DesignTimeBuild)`, so the
background design-time builds Visual Studio runs for IntelliSense execute the whole
Resizetizer pipeline in the same `obj` directory, concurrently with real builds, and
overwrite its inputs, stamps and generated files. The issue was filed the same day, after
the workaround.

**Workaround.** In design-time builds, `DisableResizetizer` is set and
`EnableMauiImageProcessing` and `EnableMauiSplashScreenProcessing` are false.

**Verify removal.** Remove the design-time `PropertyGroup`. Then:
- In Visual Studio, publish GnollHackM for Windows (MSIX) and archive for Android several
  times in a row while editing XAML and C# files so design-time builds run.
- Confirm every publish succeeds with the correct icons and splash screen.

Checks:
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | still-needed | Issue open; the Resizetizer targets on main still have no DesignTimeBuild guard.
- 2026-12-22 | Microsoft.Maui.Controls 11.0.20 | still-needed | dotnet/maui#41985 adds DesignTimeBuild conditions to the Resizetizer targets; it is in candidate/11.0.1xx-sr3, not released. The issue is still open.

## WA-MAUI-0027: EvaluateJavaScriptAsync wraps scripts in eval, which a Content Security Policy refuses

- Status: active
- Added: 2026-10-20 (from git history)
- GnollHack version: 3.28 (428)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 11.0.0-rc.2.26505.5; Microsoft.Maui.Controls 10.0.120
- Platforms: Linux, Windows (Avalonia), Windows (MAUI)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-11-01
- Code: `win/win32/xpl/GnollHackM/Platforms/Avalonia/GHAvaloniaOverseerHost.cs` (`NativeWebViewHost.InvokeScriptAsync`); `win/win32/xpl/GnollHackX/GnollHackX/Pages/Game/OverseerPage.xaml.cs` (`OverseerPage.SendToolResponse`); `win/win32/xpl/GnollHackX/GnollHackX/Pages/Game/OverseerPage.xaml.cs` (`OverseerPage.SendPickedFilesToJs`); `win/win32/xpl/GnollHackM/Platforms/Avalonia/GHAvaloniaWebScriptHost.cs` (`GHAvaloniaWebScriptHost.EvaluateAsync`); `win/win32/xpl/GnollHackM/Platforms/Windows/GHWinUIWebScriptHost.cs` (`GHWinUIWebScriptHost.EvaluateAsync`)
- Remove when: `WebView.EvaluateJavaScriptAsync` runs scripts without `eval` in Microsoft.Maui.Controls releases that GnollHack's Avalonia and WinUI 3 builds use, and Verify removal passes.

**Symptom.** On the Avalonia flavor, tool responses and picked files sent to the Overseer
page never arrive: WebKitGTK refuses the script under the page's Content Security Policy,
which does not allow `unsafe-eval`.

**Cause.** On every platform except Android, MAUI's `WebView.EvaluateJavaScriptAsync`
escapes the script and wraps it in `eval(...)` (with `JSON.stringify` except on WinUI)
before handing it to the platform, so a page whose CSP forbids eval refuses it. The
wrapper is unchanged on MAUI's main branch.

**Workaround.** Under Avalonia, `OverseerPage` sends its scripts through
`NativeWebViewHost.InvokeScriptAsync`, which calls Avalonia's `NativeWebView.InvokeScript`
directly, without MAUI's wrapper. The MAUI flavors still use `EvaluateJavaScriptAsync` for
these. On WinUI 3, the in-app browser's controller script host avoids the wrapper too:
`GHWinUIWebScriptHost` calls `CoreWebView2.ExecuteScriptAsync` directly.

**Verify removal.** In `SendToolResponse` and `SendPickedFilesToJs`, use
`DisplayWebView.EvaluateJavaScriptAsync` under Avalonia too. Then:
- Build the Avalonia flavor and run it on Linux.
- Open the Overseer, let it call a tool and attach a file, and confirm the page receives
  both.
- In `GHAvaloniaWebScriptHost.EvaluateAsync`, use `DisplayWebView.EvaluateJavaScriptAsync`
  too, and confirm the in-app browser's controller focus works on Linux with CEF and with
  `GNOLLHACK_WEBVIEW=native`, including on github.com, which has a strict Content Security
  Policy.
- In `GHWinUIWebScriptHost.EvaluateAsync`, do the same, and confirm the focus ring on the
  WinUI 3 build, on github.com too.

Checks:
- 2026-10-23 | Microsoft.Maui.Controls 11.0.0-rc.2.26505.5 | still-needed | No upstream issue found; WebView.cs on main still wraps scripts in eval.
- 2026-11-01 | Microsoft.Maui.Controls 10.0.120 | unverified | Extended to WinUI 3's controller script host on the strength of the same wrapper in MAUI's source; not run without the workaround.

## WA-MAUI-0028: FormattedText lines get uneven heights when spans mix fonts

- Status: active
- Added: 2026-07-12 (from git history)
- GnollHack version: 3.2 (395)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 10.0.71 (iOS: 10.0.51)
- Platforms: Android, iOS
- Upstream issue: https://github.com/dotnet/maui/issues/36534
- Upstream status when added: unknown
- Upstream status: wontfix
- Last checked: 2026-12-22
- Code: `win/win32/xpl/GnollHackM/App.xaml.cs` (`uniformLineHeightHandler`)
- Remove when: never (upstream declined), unless MAUI later offers a uniform line height for mixed-font FormattedText and Verify removal passes.

**Symptom.** A Label whose FormattedText mixes fonts, such as body text with inline
monospace code, shows visibly uneven spacing: lines that contain the taller font are
taller than the others.

**Cause.** CoreText on iOS and StaticLayout on Android size each line from the tallest
font on it, and MAUI offers no way to set a uniform absolute line height for
FormattedText. MAUI's own `MapLineHeight` also applies a per-line relative multiplier
that overrides an absolute height set afterwards. Upstream declined the proposal: line
heights are relative multipliers of each font's own metrics by design.

**Workaround.** `uniformLineHeightHandler` post-processes the platform text after MAUI
sets it: on iOS it sets equal minimum and maximum line heights on every paragraph style,
and on Android it disables font padding and applies an absolute line height span. It is
appended to both the `FormattedText` and the `LineHeight` mappings so that MAUI's
`MapLineHeight` cannot undo it.

**Verify removal.** On a MAUI release that implements the proposal:
- Remove the two `AppendToMapping` registrations of `uniformLineHeightHandler`.
- Build for Android and iOS, and open a text window whose lines mix the body font with
  the monospace font.
- Every line must have the same height.

Checks:
- 2026-10-23 | Microsoft.Maui.Controls 10.0.120 | still-needed | dotnet/maui#36534 is open (proposal/open).
- 2026-12-22 | Microsoft.Maui.Controls 11.0.20 | still-needed | dotnet/maui#36534 was closed as not planned on 2026-10-25.

## WA-MAUI-0029: Shell shows its navigation bar at startup before hiding it for the first page

- Status: active
- Added: 2026-10-31
- GnollHack version: 3.33 (433)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 10.0.120
- Platforms: iOS
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-10-31
- Code: `win/win32/xpl/GnollHackM/Platforms/iOS/CustomShellRenderer.cs` (`CustomSectionRenderer.ViewDidLoad`)
- Remove when: A Microsoft.Maui.Controls release GnollHack uses never shows the navigation bar of a first page with `Shell.NavBarIsVisible` false, and Verify removal passes.

**Symptom.** At app start on iOS 27, a gray bar slides up out of the top of the screen at the
handover from the launch screen to the main page. The page resizes as the bar goes, so the
logos on it jump. It looks like a status bar flash, but it is not one.

**Cause.** `ShellSectionRenderer` is a `UINavigationController`, whose bar is visible until
something hides it. For a page with `Shell.NavBarIsVisible` false, MAUI hides it from
`WillShowViewController`, not when the renderer is created. `NavBarVisibilityAnimationEnabled`
defaults to true, which makes that hide animated when UIKit reports an animated show. The bar
has an opaque system background, and while it shows it adds to the page's top safe area. It is
not known why iOS 26 was not seen to show this. The Liquid Glass design, which apps linked
against the iOS 27 SDK cannot opt out of, is unconfirmed as the difference.

**Workaround.** `CustomSectionRenderer.ViewDidLoad` calls `SetNavigationBarHidden(true, false)`,
so the bar is hidden without animation before it is first drawn. No page in GnollHack's Shell
uses the navigation bar.

**Verify removal.** Remove the `SetNavigationBarHidden` call from
`CustomSectionRenderer.ViewDidLoad`. Then:
- Build for iOS and run on an iOS 27 device.
- Watch several cold launches at the handover from the launch screen to the main page.
- Confirm that no gray bar appears and that the logos do not move when the main page first shows.

Checks:
- 2026-10-31 | Microsoft.Maui.Controls 10.0.120, iOS 27.2, workload ios 27.0.10722 | still-needed | Device test by the user: the gray bar and the logo jump are present without the call and gone with it.

## WA-MAUI-0030: Shell reports the status bar as visible while a modal page has no handler

- Status: active
- Added: 2026-10-31
- GnollHack version: 3.33 (433)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 10.0.120
- Platforms: iOS
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-10-31
- Code: `win/win32/xpl/GnollHackM/Platforms/iOS/CustomShellRenderer.cs` (`CustomShellRenderer.PrefersStatusBarHidden`)
- Remove when: `ShellRenderer` keeps the status bar hidden while a modal page is being set up, in a Microsoft.Maui.Controls release GnollHack uses, and Verify removal passes.
- Related: WA-MAUI-0004

**Symptom.** With the status bar hidden, the iOS battery meter shows for a moment the first time
the Settings page is opened after a launch. The other status bar items have no time to appear.

**Cause.** `ShellRenderer.PrefersStatusBarHidden` returns true only when `Shell.CurrentPage` has
`StatusBarHiddenMode.True`, and `Shell.CurrentPage` returns the top modal page.
`ModalNavigationManager.PushModalAsync` adds the page to the modal stack before `PresentModal`
creates its handler, and GnollHack's mapping sets the mode only when that handler connects. Until
then Shell reports the bar as visible. This is read in MAUI's source and fits the device test; the
timing was not traced. Slow first-time creation of the Settings page's many controls is the likely
reason it was seen only then, which is unconfirmed.

**Workaround.** `CustomShellRenderer` overrides `PrefersStatusBarHidden` to return
`StatusBarVisibility.RequestedHidden`, whichever page is on top. The setting is app-wide, so the
page's own value adds nothing at this level. Presented pages still use it through the modal wrapper.

**Verify removal.** Remove the `PrefersStatusBarHidden` override from `CustomShellRenderer`. Then:
- Build for iOS and run on an iOS 27 device with Hide Status Bar on.
- Launch the app fresh and open Settings from the main screen. Repeat several times.
- Confirm that the battery meter never appears as the page opens.

Checks:
- 2026-10-31 | Microsoft.Maui.Controls 10.0.120, iOS 27.2, workload ios 27.0.10722 | still-needed | Device test by the user: the battery meter shows without the override and is gone with it.

## WA-MAUI-0031: ScrollView's load-time focus shows a focus rectangle around it

- Status: active
- Added: 2026-11-01
- GnollHack version: 3.35 (435)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 10.0.120
- Platforms: Windows (MAUI)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-11-01
- Code: `win/win32/xpl/GnollHackM/Platforms/Windows/App.xaml` (`ScrollViewer` style)
- Remove when: `ScrollViewHandler` no longer leaves its `ScrollViewer` focused after the load-time focus pass, in a Microsoft.Maui.Controls release GnollHack uses, and Verify removal passes.

**Symptom.** On Windows, a black rectangle appears around a page's scroll area, such as the Game
Menu's buttons, when the page opens. It was seen while playing with a controller, and went away
after a few openings or switching apps.

**Cause.** `ScrollViewHandler` (dotnet/maui#37428) makes the `ScrollViewer` a tab stop while it
loads, so that WinUI's load-time focus does not land on an entry, and then restores the value. The
`ScrollViewer` is left with focus. WinUI turns programmatic focus into keyboard focus, and draws
the rectangle, when its last input device was a keyboard or a gamepad; after the mouse it draws
none. XInput is not an input device to WinUI, so controller play leaves that state unchanged. This
is read in MAUI's and WinUI's source and fits the report; which earlier input set the state was not
traced.

**Workaround.** An implicit style in the WinUI `App.xaml` sets `UseSystemFocusVisuals` to false on
every `ScrollViewer`, as it already does on `Button`. Scroll areas are not otherwise focus targets,
so nothing else loses a focus rectangle.

**Verify removal.** Remove the `ScrollViewer` style from `App.xaml`. Then:
- Build for Windows and run it. Press a key on the keyboard without moving the mouse afterward.
- Open the Game Menu with a key or a controller button.
- No rectangle may appear around its buttons.

Checks:
- 2026-11-01 | Microsoft.Maui.Controls 10.0.120 | unverified | Seen by the user on the Game Menu. The style has not yet been tested. One issue search found nothing.

## WA-MAUI-0032: Input-transparent layout loses its background when its handler is created

- Status: active
- Added: 2026-11-17
- GnollHack version: 3.42 (442)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 11.0.10
- Platforms: Windows (MAUI)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-11-17
- Code: `win/win32/xpl/GnollHackX/GnollHackX/MainPage.xaml.cs` (`MainPage.InitializeGamepadNavigation`)
- Remove when: `LayoutHandler.SetVirtualView` no longer removes the background layer of an input-transparent layout, in a Microsoft.Maui.Controls release GnollHack uses, and Verify removal passes.

**Symptom.** On Windows, the controller hint above the mode switches on the main page has no shaded
box behind its text. The other platforms draw it.

**Cause.** On Windows a layout that is input transparent cannot keep its own `Background`, so
`LayoutPanel.MakeInputTransparent` draws it with an extra child canvas (dotnet/maui#30311, which
fixed dotnet/maui#17389). `LayoutHandler.SetVirtualView` runs the property mappers, which add that
canvas, and then clears the panel's children before adding the layout's own. The canvas is removed,
and it comes back only when `Background` or `InputTransparent` is mapped again. A layout that has
its background and its input transparency before its handler exists therefore shows none.
`modeDescriptionBackground` is one: it inherits `InputTransparent` from `modeDescriptionGrid`, and
its color is set in the page's constructor. This is read in MAUI's source at tag 11.0.10. The UI
test that came with dotnet/maui#30311 sets the properties after the page is shown, and does not
cover this case.

**Workaround.** `MainPage.InitializeGamepadNavigation` maps `Background` again from the layout's
`HandlerChanged` event, which is raised after `SetVirtualView` returns. The mapper then puts the
canvas back.

**Verify removal.** Remove the `HandlerChanged` subscription and its tag from
`MainPage.InitializeGamepadNavigation`. Then:
- Build for Windows and run it with a game controller connected.
- On the main page, move the focus to Classic Mode.
- A shaded box must show behind "Death is permanent.".

Checks:
- 2026-11-17 | Microsoft.Maui.Controls 11.0.10 | unverified | Read in MAUI's source at tag 11.0.10; unchanged on main at efe63adf42. The user reported the missing box. The workaround has not yet been tested. Issue searches found only the closed dotnet/maui#17389 and dotnet/maui#23436.

## WA-MAUI-0033: An awaited MAUI animation resumes inside the animation frame callback

- Status: active
- Added: 2026-11-19
- GnollHack version: 3.43 (443)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 11.0.10
- Platforms: all
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-11-19
- Code: `win/win32/xpl/GnollHackX/GnollHackX/MainPage.xaml.cs` (`MainPage.StartUpTasks`)
- Remove when: `AnimateToAsync` completes its task asynchronously in a Microsoft.Maui.Controls release GnollHack uses, and Verify removal passes.

**Symptom.** On Android the whole first-launch `StartUpTasks` ran inside `Choreographer.doFrame`, in a
`ValueAnimator` update callback, so no frame was drawn and no posted message, the window's first-draw
report included, ran until it finished. A player's device hit an "Application does not have a focused
window" ANR there (GNOLLHACK-JP).

**Cause.** `ViewExtensions.AnimateToAsync` creates its `TaskCompletionSource<bool>` without
`TaskCreationOptions.RunContinuationsAsynchronously` and completes it from the animation's finished
callback. On Android that callback runs in `PlatformTicker`'s `ValueAnimator.Update` handler, and with
the UI thread's `SynchronizationContext` current, `await view.FadeToAsync(...)` resumes inline there.
`MainPage.StartFadeLogoIn` awaits two such fades, so `StartUpTasks` started inside the second fade's
last frame. The inline completion is the same on every platform; its effect was observed on Android.
Read in MAUI's source at tag 11.0.10 (`src/Controls/src/Core/ViewExtensions.cs`,
`src/Core/src/Animations/PlatformTicker.Android.cs`).

**Workaround.** `MainPage.StartUpTasks` starts its image decode on a worker and then awaits
`Task.Yield()`, which moves the rest of it to a later message on the UI thread, after the animation frame
has finished.

**Verify removal.** Remove the `await Task.Yield();` line and its tag from `MainPage.StartUpTasks`, and
put `System.Diagnostics.Debug.WriteLine("StartUpTasks stack: " + Environment.StackTrace);` as its first
statement. Then:
- Build for Android, Debug, and start debugging on a device, so that the process starts fresh.
- Read the `StartUpTasks stack:` line in Visual Studio's Output window.
- The workaround is no longer needed if that stack has no `OnAnimationUpdate` and no `PlatformTicker`
  frame.

Checks:
- 2026-11-19 | Microsoft.Maui.Controls 11.0.10 | unverified | Read in MAUI's source at tag 11.0.10. Runbook check M2 of sentry_startup_fixes_aggregate observes the stack before and after the yield on a device. Searches of dotnet/maui for AnimateToAsync, RunContinuationsAsynchronously and FadeTo continuations found nothing.

## WA-MAUI-0034: Unpackaged Windows preferences are rewritten in place and silently reset when unreadable

- Status: active
- Added: 2026-12-02
- GnollHack version: 3.49 (449)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 11.0.10
- Platforms: Windows (MAUI)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-12-02
- Code: `win/win32/xpl/GnollHackM/Platforms/Windows/GHWinUIEssentials.cs` (`GHWinUIEssentials.InstallPreferences`); `win/win32/xpl/GnollHackM/Platforms/Windows/App.xaml.cs` (`App.App`)
- Remove when: MAUI's unpackaged Windows Preferences write the file atomically and keep an unreadable file instead of discarding it, in a Microsoft.Maui.Controls release GnollHack uses, and Verify removal passes.

**Symptom.** On the unpackaged Windows build (Steam), all preferences came back empty after an
interrupted run, and with them the start-of-life reset deleted the player's saved games (crash report
`crash_report-430-48`, 2026-12-02).

**Cause.** `UnpackagedPreferencesImplementation.Save` rewrites `<AppDataDirectory>\..\Settings\preferences.dat`
on every `Set` with `File.Create` and then serializes into it, so a process killed in between leaves
an empty or truncated file. `Load` catches the `JsonException` and starts empty without a trace. Read
in MAUI's source at tag 11.0.10, `src/Essentials/src/Preferences/Preferences.windows.cs`. The same
`File.Create` also makes two concurrent `Set` calls throw `IOException`
(https://github.com/dotnet/maui/issues/27167).

**Workaround.** On an unpackaged build, `GHWinUIEssentials.InstallPreferences` installs
`GHFilePreferences` into the `Preferences` facade with `UnsafeAccessor` before anything reads it, and
registers it in DI, so that DI consumers and MAUI's facade bridge use the same instance. It reads and
writes the same file in the same format, writes through a temporary file and a move, serializes writers,
and moves an unparsable file to `preferences.dat.corrupt` and reports it. The start-of-life reset no
longer deletes player data, so a lost preferences file costs settings only. It relies on MAUI's internal
`Preferences.SetDefault(IPreferences)`; if installation fails, the app log and Sentry get
`Preferences workaround not installed`. A file that could not be read is copied to
`preferences.dat.unread` before it is replaced.

**Verify removal.** Read `Preferences.windows.cs` at the new MAUI tag: `Save` must write through a
temporary file and replace, and `Load` must not discard an unreadable file silently. If so, remove the
`InstallPreferences` call from `App.xaml.cs` and the method from `GHWinUIEssentials.cs`, with both tags,
build Debug x64, and on a Windows PC: start the app, change a setting, exit, replace `preferences.dat`
with an empty file, and start again. The workaround is no longer needed if MAUI keeps the unreadable
file and a game saved before that is still offered by `Play Game`.

Checks:
- 2026-12-02 | Microsoft.Maui.Controls 11.0.10 | still-needed | Read in MAUI's source at tag 11.0.10 and on main as of 2026-11-14; both write with File.Create and catch JsonException. Searches of dotnet/maui for preferences.dat, unpackaged preferences and corrupt preferences found only #27167, a related concurrency symptom.

## WA-MAUI-0035: An animation on a destroyed window throws ObjectDisposedException

- Status: active
- Added: 2026-12-07
- GnollHack version: 3.52 (452)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 11.0.10
- Platforms: iOS, Windows
- Upstream issue: https://github.com/dotnet/maui/issues/40928, https://github.com/dotnet/maui/issues/34057
- Upstream status when added: reported
- Upstream status: reported
- Last checked: 2026-12-22
- Code: `win/win32/xpl/GnollHackX/GnollHackX/MainPage.xaml.cs` (`MainPage.ContentPage_Appearing`)
- Remove when: GnollHack uses a Microsoft.Maui.Controls release with fixes for both issues, and Verify removal passes.
- Related: GNOLLHACK-KE, WA-MAUI-0016

**Symptom.** On iOS, a scene torn down during startup made the next fade in `MainPage.StartFadeIn` throw
`ObjectDisposedException` for `IServiceProvider`, which the startup handler reported and rethrew
(GNOLLHACK-KE).

**Cause.** `IWindow.Destroying()` disposes the window's service scope on every platform except Android,
while the page's handlers stay connected. `ViewExtensions.GetAnimationManager` resolves
`IAnimationManager` from the handler's context, so an animation started afterwards meets the disposed
scope. Read in MAUI's source at tag 11.0.10 (`src/Controls/src/Core/Window/Window.cs`,
`src/Controls/src/Core/ViewExtensions.cs`).

**Workaround.** `ContentPage_Appearing` treats an `ObjectDisposedException` after its window was
destroyed as teardown: a log line with the exception message, no report, no rethrow
(`GHCaughtExceptionPolicy.IsWindowTeardown`). `MainPage`'s window-lifetime checks keep its fades from
starting on a destroyed window; they are GnollHack's own lifecycle handling, not part of this workaround,
which is the safety net for anything else the startup chain touches.

**Verify removal.** At the Microsoft.Maui.Controls tag GnollHack moves to, read `IWindow.Destroying()` in
`src/Controls/src/Core/Window/Window.cs`: on iOS and on Windows it must disconnect the page's handlers
before `DisposeWindowScope()`. If it does, replace
`GHCaughtExceptionPolicy.IsWindowTeardown(ex, IsWindowDestroyed)` in `MainPage.ContentPage_Appearing`
with `GHCaughtExceptionPolicy.IsCancellation(ex)`, remove the tag, and build.

Checks:
- 2026-12-07 | Microsoft.Maui.Controls 11.0.10 | still-needed | Read in MAUI's source at tag 11.0.10. dotnet/maui#40928 and #34057 open; the iOS fix dotnet/maui#40933 is merged into candidate/11.0.1xx-sr3, and dotnet/maui#40457 into candidate/11.0.1xx-sr2.
- 2026-12-22 | Microsoft.Maui.Controls 11.0.20 | still-needed | The iOS fix dotnet/maui#40933 was reverted in candidate/11.0.1xx-sr3 by dotnet/maui#41232, and dotnet/maui#40457 was reverted by dotnet/maui#40486 before 11.0.20. On Windows, the candidate disconnects the page's handlers before DisposeWindowScope; not released. Both issues are open.

## WA-MAUI-0036: Editor text over 5000 characters is cut on Android 12 and later

- Status: active
- Added: 2026-12-09
- GnollHack version: 3.53 (453)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 11.0.20
- Platforms: Android
- Upstream issue: https://github.com/dotnet/maui/issues/41599, https://github.com/dotnet/maui/issues/38666
- Upstream status when added: reported
- Upstream status: fixed-unreleased
- Fixed upstream in: https://github.com/dotnet/maui/pull/41620
- Last checked: 2026-12-22
- Code: `win/win32/xpl/GnollHackM/App.xaml.cs` (`App` constructor, EditorHandler `IsReadOnly` and `Keyboard` mappings)
- Remove when: GnollHack uses a Microsoft.Maui.Controls release in which an Android `Editor` keeps text longer than 5000 characters, and Verify removal passes.
- Related: GNOLLHACK-KN

**Symptom.** On Android 12 and later, an `Editor` that holds more than 5,000 characters when its
handler is created loses everything after the 5,000th character. With Microsoft.Maui.Controls 11.0.20
the app then closes with `IndexOutOfBoundsException: setSpan (N ... N) ends beyond length 5000`. In
GnollHack this was the main menu's Options button, whose editor holds the default options file of
about 10,900 characters (GNOLLHACK-KN).

**Cause.** Android's `TextView` caps an editable single-line text at 5,000 characters: when the input
type becomes single-line and no `InputFilter.LengthFilter` is installed, `applySingleLine` installs one
and sets the text again. MAUI's `EditTextExtensions.SetInputType` assigns the keyboard's input type,
which has no multi-line flag, and adds the multi-line flag for an `Editor` afterwards, so the cap
applies for a moment. Since 11.0.20 (dotnet/maui#40191) `EditorHandler.MapIsReadOnly` sets the text
and calls `SetInputType` before `MaxLength` is mapped, which is what installs MAUI's own length
filter, and `SetInputType` then restores the earlier selection without clamping it. The upstream issue
describes the cut without the crash on 10.0.80. Read in MAUI's source at tag 11.0.20
(`src/Core/src/Handlers/Editor/EditorHandler.Android.cs`,
`src/Core/src/Platform/Android/EditTextExtensions.cs`) and in `TextView.java` on the Android 12 to 16
release branches.

**Workaround.** The `App` constructor prepends a call to `SetLengthFilter(editor.MaxLength)` to the
editor handler's `IsReadOnly` and `Keyboard` mappings, the two that call `SetInputType`. MAUI's length
filter is then installed before the input type first changes, Android does not install its own, and
the text is not cut.

**Verify removal.** Remove the tagged statements from the `App` constructor and build for Android. On a
device or emulator with Android 12 or later, with an options file longer than 5,000 characters (the
default one is), tap Options on the main menu. The editor must open, its text must run to the end of
the file, and Close without an edit must not ask about unsaved changes. If the app closes or the text
is cut, restore the statements.

Checks:
- 2026-12-09 | Microsoft.Maui.Controls 11.0.20 | still-needed | Reproduced in a scratch app on an Android 14 emulator: without the mappings the app closes with the exception, with them a 10,944-character text is kept. dotnet/maui#38666 is open.
- 2026-12-09 | Microsoft.Maui.Controls 11.0.20 | still-needed | Filed dotnet/maui#41599 for the 11.0.20 crash, with the reproduction hyvanmielenpelit/MauiAndroidEditorLongTextCrashRepro: on an Android 14 emulator 11.0.10 keeps a 6,000-character text and 11.0.20 crashes. With the workaround the Options editor opens whole in GnollHack on a device.
- 2026-12-22 | Microsoft.Maui.Controls 11.0.20 | still-needed | dotnet/maui#41599 closed as fixed; dotnet/maui#38666 is open. dotnet/maui#41620 installs MAUI's length filter before the input type changes; it is in candidate/11.0.1xx-sr3, not released.

## WA-MAUI-0037: Border is five native elements and a composition clip on Windows

- Status: removed
- Added: 2026-12-17
- GnollHack version: 3.59 (459)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 11.0.20
- Platforms: Windows (MAUI)
- Upstream issue: https://github.com/dotnet/maui/issues/41481, https://github.com/microsoft/microsoft-ui-xaml/issues/13339
- Upstream status when added: reported
- Upstream status: reported
- Last checked: 2026-12-17
- Code: `win/win32/xpl/GnollHackX/GnollHackX/Controls/CustomBorder.cs` (`CustomBorderHandler`); `win/win32/xpl/GnollHackM/MauiProgram.cs` (`MauiProgram.CreateMauiApp`)
- Remove when: MAUI's `BorderHandler` on Windows draws a rectangle or rounded rectangle with solid brushes as one native element, without a `Path`, a clip host or a `WrapperView`, in a release GnollHack uses, and Verify removal shows no measurable difference.
- Related: KI-WINUI-0001, WA-WINUI-0002
- Removed: 2026-12-17, 3.59 (459)

**Symptom.** On Windows, pages built from many bordered boxes open slowly and cause garbage collections: in a benchmark of
GnollHack's Key Bindings row, `Border` was about half of the row's cost, and a trace of ten Key Bindings opens and closes
showed CsWinRT memory-pressure gen2 collections triggered inside `BorderHandler`.

**Cause.** On Windows, `BorderHandler` (MAUI 11.0.20) makes a `ContentPanel` whose constructor creates a `Path` for the
fill and stroke, always enables a content clip host whose clip update calls
`ElementCompositionPreview.GetElementVisual` (slower with every hand-off visual in the window, microsoft/microsoft-ui-xaml#13339),
rebuilds a XAML path geometry on every size change, and maps the background four times with a new brush each time.
`ViewExtensions.NeedsContainer` also wraps every `Border` with a shape or stroke in a `WrapperView` that draws nothing for
it. Every WinRT object reference adds 1000 bytes of GC memory pressure through CsWinRT. dotnet/maui#41481 covers the eager
`Path` and the clip rebuild; no issue asks for a one-element path for the common rectangle.

**Workaround.** `CustomBorder` derives from `Border`; on Windows `CustomBorderHandler` makes one WinUI `Grid` subclass,
`CustomBorderPanel`, which draws the background, stroke and corner radii itself, clips its content to rounded corners, and
forwards layout to `Border.CrossPlatformMeasure` and `CrossPlatformArrange`. Solid colors share cached brushes. There is
a `WrapperView` only for `Clip` or `Shadow`. Code that makes a `Border` (`GHFlatButton`, `GHSegmentedControl` and
`KeyBindingsStyle`) makes a `CustomBorder`.

**Verify removal.** Remove the registration and its tag from `MauiProgram.CreateMauiApp`, so that `CustomBorder` uses
MAUI's `BorderHandler`. Then:
- Build GnollHackM for Windows in Release and open the Key Bindings page: it looks the same as with the workaround.
- Run the benchmark case `ph:key-cborder:40:0` against `ph:key:40:0` in `C:\hmp\MauiListBench` on the new MAUI release
  (isolated processes, `DOTNET_TieredCompilation=0`, `DOTNET_ReadyToRun=0`), and trace ten Key Bindings opens and closes
  for gen2 collections: neither is measurably worse without the workaround.

Checks:
- 2026-12-17 | Microsoft.Maui.Controls 11.0.20 | still-needed | Benchmark: key 158.3 ms, key-cborder 112.5 ms per 40 rows without GC; gen2 per build about 2.9 and 1.0
- 2026-12-17 | Microsoft.Maui.Controls 11.0.20 | removed | Removed by choice, not fixed upstream: Key Bindings opened 164 ms faster (median 976 against 1140 ms) with a third fewer gen2 collections, but its strokes sat on the pixel grid and looked harsher than MAUI's off-grid stroke, and the gain did not justify the code

## WA-MAUI-0038: CollectionView shows no items after a hidden ancestor is shown on iOS

- Status: active
- Added: 2026-12-19
- GnollHack version: 3.61 (461)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 11.0.20
- Platforms: iOS
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-12-19
- Code: `win/win32/xpl/GnollHackX/GnollHackX/Pages/MainScreen/KeyBindingsPage.Layout.cs` (`KeyBindingsPage.RelayoutActionsList`); `win/win32/xpl/GnollHackX/GnollHackX/Pages/MainScreen/KeyBindingsPage.Layout.cs` (`KeyBindingsPage.OpenDropdown`); `win/win32/xpl/GnollHackX/GnollHackX/Pages/MainScreen/KeyBindingsPage.Layout.cs` (`KeyBindingsPage.AttachActionsListRelayout`)
- Remove when: MAUI's `Items2` CollectionView handler on iOS lays a CollectionView out again when it gets its size after an ancestor is shown, in a release GnollHack uses, and Verify removal passes.
- Related: WA-MAUI-0039

**Symptom.** On iOS, the search dropdown of the Key Bindings page's one-column form opens with an empty
action list: the filter segments show, but there are no rows and no empty view.

**Cause.** Inferred from the MAUI source at 11.0.20, and not yet confirmed on a device. The list
(`ActionsView`) sits in `ActionPanel`, which stays hidden until the dropdown opens. On iOS, MAUI uses
`CollectionViewHandler2` on a `UICollectionViewCompositionalLayout`, and a comment in
`ItemsViewController2.ViewDidLoad` says that this layout does not invalidate on a bounds change.
`ItemsViewController2.UpdateVisibility` reloads and re-lays out the native view only when the
CollectionView's own `IsVisible` changes, not an ancestor's. The list is laid out at zero size while hidden,
and is apparently not laid out again when the dropdown gives it a size. A later iPhone trace showed the hidden
list with a 374x232 frame and all its rows created at zero height (`WA-MAUI-0039`), so the zero size is
probably the rows', not the list's.

**Workaround.** After the dropdown opens, and whenever the list's size changes while it is shown, the page
posts `RelayoutActionsList`. That invalidates the native collection view's layout, reloads it and lays it out.
The call is posted because MAUI raises `SizeChanged` before it sets the native frame. In Debug builds the
method logs the list's bounds and its number of visible cells.

**Verify removal.** Remove the `PostToUiThread(RelayoutActionsList)` calls in `OpenDropdown` and
`AttachActionsListRelayout`. Then:
- Build for iOS and run on an iPhone in portrait, with a hardware keyboard connected, so that the page uses
  its one-column form.
- Open Settings > Key Bindings, tap the Search actions triangle, and confirm that the action rows show. Close
  the dropdown, type into the search box, and confirm that the filtered rows show too.

Checks:
- 2026-12-19 | Microsoft.Maui.Controls 11.0.20 | still-needed | Seen on an iPhone: empty dropdown list; cause inferred from the MAUI source. The workaround awaits device check M3 of developer_runbook_v2.md (plans: hyvanmielenpelit/GnollHack/2026-12-19/key_bindings_ios_dropdowns).
- 2026-12-19 | Microsoft.Maui.Controls 11.0.20 | unverified | An iPhone trace showed the hidden list with a 374x232 frame and all 252 rows created at zero height, so the recorded cause is probably incomplete. Since WA-MAUI-0039 the rows are created while the list is shown; whether this workaround is still needed is to be re-checked (plans: hyvanmielenpelit/GnollHack/2026-12-19/key_bindings_ios_open_layout).

## WA-MAUI-0039: CollectionView under a hidden ancestor creates every row on iOS

- Status: active
- Added: 2026-12-19
- GnollHack version: 3.61 (461)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 11.0.20
- Platforms: iOS
- Upstream issue: https://github.com/dotnet/maui/issues/42081
- Upstream status when added: unreported
- Upstream status: fixed-unreleased
- Fixed upstream in: https://github.com/dotnet/maui/pull/41501, https://github.com/dotnet/maui/pull/42119
- Last checked: 2026-12-22
- Code: `win/win32/xpl/GnollHackX/GnollHackX/Pages/MainScreen/KeyBindingsPage.Layout.cs` (`KeyBindingsPage.SyncActionList`); `win/win32/xpl/GnollHackX/GnollHackX/Pages/MainScreen/KeyBindingsPage.Layout.cs` (`KeyBindingsPage.OpenDropdown`); `win/win32/xpl/GnollHackX/GnollHackX/Pages/MainScreen/KeyBindingsPage.Layout.cs` (`KeyBindingsPage.CloseDropdown`); `win/win32/xpl/GnollHackX/GnollHackX/Pages/MainScreen/KeyBindingsPage.Layout.cs` (`KeyBindingsPage.ApplyForm`)
- Remove when: a MAUI release GnollHack uses contains dotnet/maui#42119, the backport of dotnet/maui#41501 (or another fix that keeps the rows of a list under a collapsed ancestor at their real heights on iOS), and Verify removal passes.
- Related: WA-MAUI-0038

**Symptom.** On an iPhone, the Key Bindings page froze for about half a second while opening, with its
first frame in the wrong layout on screen. A trace showed the hidden actions list of the one-column form
creating and binding all 252 of its rows, about 2.1 ms each, in one native layout.

**Cause.** Read in the MAUI source at 11.0.20; the effect on UIKit is inferred from the trace. Visibility is
cumulative (`VisualElement.UpdateEffectiveVisibility`, `IView.Visibility`). `TemplatedCell2` adds each row
as a logical child of the CollectionView, so a row under a hidden ancestor is collapsed, and
`LayoutExtensions.MeasureContent` measures a `ContentView` with collapsed content as zero. `TemplatedCell2`
uses that measured height for the cell, and collapses headers and footers on purpose (dotnet/maui#30924), but
not item rows. With every row at zero height, a hidden `UICollectionView` that still has a frame keeps
asking for cells until the items run out. The Key Bindings list keeps the frame it had when it was last
shown, or from the page's first layout.

**Workaround.** On iOS the list's collection is kept empty while the list is hidden.
`KeyBindingsPage.SyncActionList` copies the shown actions into it only while the side panel or the dropdown
is shown, and empties it otherwise. `OpenDropdown` fills it after showing the panel, so the rows are created
at their real heights; `CloseDropdown` and `ApplyForm` empty it before hiding the panel, so that rows already
created are not collapsed to zero height. The collection is changed in place with one Reset; `ItemsSource` is
never set again, since a new `ItemsSource` rebuilds every row. Other platforms keep the collection filled.

**Verify removal.** Remove the four tagged blocks, so that `SyncActionList` always copies and the panel's
visibility is set without it. Then:
- Build for iOS in Release and run on an iPhone in portrait, with a hardware keyboard connected, so that the
  page uses its one-column form.
- Open Settings, and in the Key Bindings row tap Edit: the page must show its keyboard with no pause of about
  half a second.
- Open the dropdown, close it by tapping an action, and tap a key on the drawn keyboard at once: it must be
  selected without a pause.

Checks:
- 2026-12-19 | Microsoft.Maui.Controls 11.0.20 | still-needed | Seen on an iPhone before the workaround: all 252 rows of the hidden list created at zero height in one native layout, about 537 ms (plans: hyvanmielenpelit/GnollHack/2026-12-19/key_bindings_ios_open_layout).
- 2026-12-19 | Microsoft.Maui.Controls 11.0.20 | still-needed | Upstream: dotnet/maui#41501 (merged to main 2026-12-08) makes LayoutExtensions.MeasureContent skip only locally hidden content, which should fix this; it is not on net11.0 or inflight/11.0.1xx-sr4, and no release contains it. A backport request is drafted (maui_issue_collectionview_hidden_ancestor_v1.md in the plans task above).
- 2026-12-19 | Microsoft.Maui.Controls 11.0.20 | still-needed | Filed dotnet/maui#42081, asking for #41501 in .NET 11 servicing; repro https://github.com/hyvanmielenpelit/maui-collectionview-hidden-ancestor (iPhone 11, iOS 27.2.1: 300 of 300 rows created while hidden, 911 ms; Pixel 6a: 0 rows).
- 2026-12-22 | Microsoft.Maui.Controls 11.0.20 | still-needed | dotnet/maui#42119 backports dotnet/maui#41501 to .NET 11 servicing; it is in candidate/11.0.1xx-sr3, not released. dotnet/maui#42081 is open.

## WA-MAUI-0040: Label keeps its old line height when its font size changes on Windows

- Status: active
- Added: 2026-12-22
- GnollHack version: 3.64 (464)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 11.0.20
- Platforms: Windows (MAUI)
- Upstream issue: https://github.com/dotnet/maui/issues/42188
- Upstream status when added: unreported
- Upstream status: reported
- Last checked: 2026-12-22
- Code: `win/win32/xpl/GnollHackM/App.xaml.cs` (`App`)
- Remove when: a MAUI release GnollHack uses updates the line height when the font changes on Windows, and Verify removal passes.
- Related: WA-AVALONIA-0033

**Symptom.** After a label with a `LineHeight` gets a larger `FontSize`, its lines overlap and the first one is cut off at
the top. Seen in the game page's message popup at 200% Screen Scale.

**Cause.** `TextBlockExtensions.UpdateLineHeight` sets `TextBlock.LineHeight`, a length in pixels, to the label's
`LineHeight` times the TextBlock's current font size. It runs only from the `LineHeight` mapping. `Label` updates only
the `Font` mapping when its font changes, and the Windows `LabelHandler.MapFont` does not set the line height again.
A font size set before the handler is created is not affected.

**Workaround.** A mapping appended to `Font` updates `LineHeight` for labels that have one.

**Verify removal.** Remove the tagged mapping. Then:
- Build for Windows and start a game in wizard mode with Screen Scale at 100%.
- From the game menu open Settings, set Screen Scale to 200% and close Settings.
- Press Ctrl+W and click the red X: the two lines of the Cancel Wish popup must not overlap, and no letter may be
  cut off at the top.

Checks:
- 2026-12-22 | Microsoft.Maui.Controls 11.0.20 | still-needed | Seen on WinUI 3 by the user; cause read in the MAUI source at 11.0.20, and unchanged on main at 3cfb21d362.
- 2026-12-22 | Microsoft.Maui.Controls 11.0.20 | still-needed | Filed dotnet/maui#42188; repro https://github.com/hyvanmielenpelit/maui-label-lineheight-fontsize. Reproduced on 10.0.120 and 11.0.20; on 9.0.120 the line height is stale too, but the text looks right, because the stacking strategy was MaxHeight before dotnet/maui#31289. The workaround fixes the repro and the popup.

## WA-MAUI-0041: MainDisplayInfoChanged re-reads the display at every tilt sensor event on Android

- Status: active
- Added: 2026-12-24
- GnollHack version: 3.65 (465)
- Component: .NET MAUI
- Package: Microsoft.Maui.Essentials
- Defective version: Microsoft.Maui.Essentials 11.0.20
- Platforms: Android
- Upstream issue: https://github.com/dotnet/maui/issues/41483
- Upstream status when added: fixed-unreleased
- Upstream status: fixed-unreleased
- Fixed upstream in: https://github.com/dotnet/maui/pull/41182
- Last checked: 2026-12-24
- Code: `win/win32/xpl/GnollHackM/Platforms/Android/AndroidDisplayListener.cs` (`AndroidDisplayListener`); `win/win32/xpl/GnollHackX/GnollHackX/GHApp.Display.cs` (`GHApp.SubscribeToDisplayChanges`)
- Remove when: GnollHack uses a MAUI release whose event leaves no Java object behind per sensor event, and Verify removal passes.
- Related: KI-RUNTIME-0002

**Symptom.** While a player holds the phone, the app makes about 285 Java peers per second, whatever the player does, and
about 55 of them wait for a garbage collection. After minutes without a collection, their cleanup can freeze the UI for
seconds on slow phones (KI-RUNTIME-0002).

**Cause.** Subscribing to `DeviceDisplay.MainDisplayInfoChanged` starts an `OrientationEventListener`, which reads the
tilt sensor. For every reading, `OnOrientationChanged` waits 500 ms and reads the whole display information again, and only
then compares it with the previous one. Each round makes five peers, and `GetDefaultDisplay` returns a `Display` that is
never disposed. PR 41182 caches the display information on main, for .NET 12. It keeps the sensor and the delayed call.

**Workaround.** On Android, GnollHack does not subscribe. `AndroidDisplayListener` registers a
`DisplayManager.IDisplayListener` and reuses one `Display` and one `DisplayMetrics`.

**Verify removal.** On Android, subscribe to `DeviceDisplay.MainDisplayInfoChanged` again instead of starting the listener.
Then:
- Publish the GC benchmark build with `-p:EnableDiagnostics=true` and install it on a phone.
- Record 3 minutes of play with the phone held in a hand, not lying on a desk, with `dotnet-dsrouter android` and
  `dotnet-trace collect --providers Microsoft-Windows-DotNETRuntime:0x3:4`.
- Count the `SetGCHandle` events of kind 11, which are the Java peers. There must be fewer than 20 per second, and none
  from `DeviceDisplayImplementation` may be left for a collection.

Checks:
- 2026-12-24 | Microsoft.Maui.Essentials 11.0.20 | still-needed | Measured on a Pixel 6a (Android 17) during 3.1 minutes of play: 49,589 of 52,262 Java peers came from the listener, and 9,825 of 9,825 `Display` peers waited for a collection. Scripted runs with the phone at rest had none. Cause read in the MAUI source at 11.0.20. Analysis: plans repository, 2026-12-24/gc_bridge_object_count.

## WA-MAUI-0042: PowerSource is Battery when a plugged-in battery is not charging on Windows

- Status: active
- Added: 2026-12-25
- GnollHack version: 3.66 (466)
- Component: .NET MAUI
- Package: Microsoft.Maui.Essentials
- Defective version: Microsoft.Maui.Essentials 11.0.20
- Platforms: Windows (MAUI)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-12-25
- Code: `win/win32/xpl/GnollHackX/GnollHackX/GHApp.Battery.cs` (`GHApp.GetBatterySign`)
- Remove when: `Battery.PowerSource` reports external power for an idle battery in a MAUI release GnollHack uses, and Verify removal passes.

**Symptom.** On a laptop that is plugged in but holds its battery below full, `Battery.PowerSource` is `Battery`, so the
status bar's battery had no sign of the charger.

**Cause.** On Windows, MAUI derives `PowerSource` from `State`. An idle battery below 100 % is `NotCharging`, which falls
into the default case and becomes `Battery`, although Windows reports external power.

**Workaround.** In the WinUI build, `NotCharging` counts as plugged in.

**Verify removal.** Remove the `#if WINDOWS` block, and build the WinUI flavor. On a laptop plugged in with charging held
below 100 % (`Windows.System.Power.PowerManager.BatteryStatus` is `Idle`), turn on **Show Battery** and start a game. The
battery in the status bar must have the plug.

Checks:
- 2026-12-25 | Microsoft.Maui.Essentials 11.0.20 | still-needed | Seen by the user on WinUI 3 with the battery held at 95 %, where Windows reported Idle and an adequate supply. Cause read in the MAUI source at 11.0.20.

## WA-MAUI-0043: A resume without a pause throws "Window was already activated" on Android

- Status: active
- Added: 2026-12-27
- GnollHack version: 3.66 (466)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 11.0.20
- Platforms: Android
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-12-27
- Code: `win/win32/xpl/GnollHackM/Platforms/Android/MainActivity.cs` (`MainActivity.CompleteMissedPause`)
- Remove when: MAUI tolerates a repeated activation on Android in a release GnollHack uses, and Verify removal passes.
- Related: WA-MAUI-0019, GNOLLHACK-MF, GNOLLHACK-JH

**Symptom.** The app closes with `InvalidOperationException: Window was already activated` when Android resumes the
activity a second time without pausing it.

**Cause.** MAUI's `Window.Activated()` throws when the window is already active, and on Android it is called from every
`onActivityResumed`. Seen once (GNOLLHACK-MF), on a Xiaomi phone with Android 14, 6 s after GnollHack asked Android to open
a Custom Tab; no pause had reached the app. Unmodified Android 14 cannot resume an activity twice without a pause, so the
repeat is attributed to the manufacturer's framework, without proof. dotnet/maui#29293 reports the same exception on
another manufacturer's Android 14 phone. It was closed without a reproduction, so it is not linked as the upstream issue.

**Workaround.** Before `base.OnResume()`, `MainActivity` checks whether its MAUI window is still active. If so, it sends a
"Repeated Android resume: window still active" warning to Sentry and calls the window's `Deactivated()`, so that MAUI's own
activation that follows is a normal one.

**Verify removal.** Disable the call to `CompleteMissedPause`, and build a Debug build for Android. Then:
- Stop the app, and start it with the integer launch extra `gnh_repeat_resume_s` set to 20:
  `adb shell am start -n <component> --ei gnh_repeat_resume_s 20`.
- Wait at the main menu. The app must survive the repeated resume that the test hook makes 20 s after the start. The hook
  has no `catch`, so a surviving process means that MAUI no longer throws.

Checks:
- 2026-12-27 | Microsoft.Maui.Controls 11.0.20 | still-needed | Without the guard, a Debug build on an Android 14 emulator closed with "Window was already activated" when the test hook resumed the activity again. With it, the same test is survived.

## WA-MAUI-0044: Window inset passes leave one object per layout on Android

- Status: active
- Added: 2026-12-27
- GnollHack version: 3.66 (466)
- Component: .NET MAUI
- Package: Microsoft.Maui.Controls
- Defective version: Microsoft.Maui.Controls 11.0.20
- Platforms: Android
- Upstream issue: https://github.com/dotnet/maui/issues/41480#issuecomment-8119338108
- Upstream status when added: unreported
- Upstream status: reported
- Last checked: 2026-12-27
- Code: `win/win32/xpl/GnollHackM/Platforms/Android/GHAndroidInsetStopper.cs` (`GHAndroidInsetStopper`); `win/win32/xpl/GnollHackX/GnollHackX/CustomContentPage.cs` (`CustomContentPage.InstallAndroidInsetStopper`)
- Remove when: GnollHack uses a MAUI release in which a window inset pass leaves no .NET object behind for each layout it reaches, and Verify removal passes.
- Related: KI-RUNTIME-0002, WA-MAUI-0012, WA-MAUI-0041

**Symptom.** Each time Android re-sends the window insets (a keyboard opening or closing, a
rotation, a page opening, the first layout of a layout that has just been attached),
`WindowInsetsCompat` objects are left for the garbage collector, one for each layout the pass
reaches: 232 when the extended-command prompt was first shown on the game page. In three minutes
of play on a Pixel 6a they were 63 % of all Java-linked objects made. On slow phones the CoreCLR
GC-bridge scan then freezes the UI thread for seconds when they are collected (KI-RUNTIME-0002).

**Cause.** `LayoutViewGroup`, `ContentViewGroup` and `MauiScrollView` each set
`MauiWindowInsetListener` on themselves when attached, whatever their `SafeAreaEdges`; only views
inside a scroll view, an app bar or a list row are left out. Android calls the listener once per
view at every pass, and each call enters .NET through
`IOnApplyWindowInsetsListenerInvoker.n_OnApplyWindowInsets`, which makes a .NET object for the
insets argument that nothing disposes.

**Workaround.** On Android 11 and later, `GHAndroidInsetStopper` replaces MAUI's listener on the
content root of every page, one level below the page's own view, and returns consumed insets, so
Android does not pass them to the layouts below. It disposes the object made for its own call. The
page's own view still receives the insets and keeps its padding for the status bar, the cutout
and the keyboard. `CustomContentPage` installs it when the page's handler is set and again when the
page appears; the stopper sets itself again after each attach, because MAUI sets its own listener
then. Pages with a web view opt out through `StopsAndroidInsetsAtContent`. On Android 8 to 10
nothing is changed, because there a view that consumes the insets also keeps them from its later
siblings.

**Verify removal.** Remove both tagged sites and the three `StopsAndroidInsetsAtContent`
overrides. Then:
- Publish the GC benchmark build with `-p:EnableDiagnostics=true` and install it on a phone.
- Start the app, continue a game, and record GC handle events with `dotnet-dsrouter android` and
  `dotnet-trace collect --providers Microsoft-Windows-DotNETRuntime:0x3:4` while the
  extended-command prompt is shown for the first time since the game page opened. Restart the app
  before a repeat: a later showing may cause no inset pass.
- Count the handles of kind 11 whose stack has `WindowInsetsCompat..ctor` reached from
  `IOnApplyWindowInsetsListenerInvoker.n_OnApplyWindowInsets` in the second of the tap.
- At least 1 and at most 12 means the workaround is no longer needed. None means no pass happened
  and the run does not count.

Checks:
- 2026-12-27 | Microsoft.Maui.Controls 11.0.20 | still-needed | Pixel 6a, Android 17: showing the extended-command prompt for the first time on the game page made 234 `WindowInsetsCompat` objects at the listener entry without the workaround and 5 with it.
- 2026-12-27 | Microsoft.Maui.Controls 11.0.20 | still-needed | Reported as a comment on dotnet/maui#41480, the maintainers' audit of Android peer allocations, with a reproduction from the stock template: 111 layouts give 116 `WindowInsetsCompat` peers at each dispatch on an Android 14 emulator. On main, read on 2026-12-27, the listener is still set on every layout; dotnet/maui#42517 reduces what is allocated inside each call, not the calls.
