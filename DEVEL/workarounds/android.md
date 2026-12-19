# Android Workarounds

- Component: .NET for Android, the Android OS, AndroidX and Google Play libraries
- Upstream: https://github.com/dotnet/android, https://issuetracker.google.com
- ID prefix: WA-ANDROID

Entries follow the schema in [README.md](README.md). Append workarounds before the
`<!-- known-issues -->` line if there is one, otherwise at the end of the file, and known
issues at the end of the file. Never renumber or reuse an ID.

<!-- entries -->

## WA-ANDROID-0001: Choreographer frameTimeNanos can be one refresh stale

- Status: active
- Added: 2026-10-02 (from git history)
- GnollHack version: 3.21 (421)
- Component: Android OS
- Package: Android
- Defective version: unknown
- Platforms: Android
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackX/GnollHackX/Performance/GHSmoothnessMetrics.cs` (`GHSmoothnessMetrics.CorrectStaleVsync`)
- Remove when: Choreographer's frameTimeNanos matches the vsync HWUI records for the same frame on the Android versions GnollHack is measured on, and Verify removal passes.

**Symptom.** The performance suite's smoothness analysis misattributes frames: for whole
runs at a time, the vsync time of each frame callback is one refresh earlier than the
vsync HWUI reports for the same `doFrame`, so frame lateness and dropped frames come out
wrong.

**Cause.** Android's Choreographer sometimes hands the frame callback a `frameTimeNanos`
one refresh older than the intended vsync that FrameMetrics records for the same frame.
The documentation does not describe this.

**Workaround.** The analysis matches each tick to the FrameMetrics report of the same
`doFrame` (the latest intended vsync at or before the callback start). Where the two differ
by one refresh, within 1 ms, it uses HWUI's vsync; ticks without a matching report take
their neighbors' state. The raw CSV keeps the original value, and
`smoothness.vsyncCorrectedShare` reports the share of ticks corrected
(`DEVEL/performance/README.md`, "Stale vsync correction").

**Verify removal.** Without changing the code:
- Run the Android performance suite with FrameMetrics coverage on current Android versions.
- Confirm that `smoothness.vsyncCorrectedShare` is 0 in every run.
- Then remove `CorrectStaleVsync` and its call, rebuild, rerun, and confirm the smoothness
  figures are unchanged.

Checks:
- 2026-10-23 | Android (device version not re-tested), workload android 36.1.118 | unverified | Seeded from git history; no upstream report exists.

## WA-ANDROID-0002: Samsung devices report no rounded corners

- Status: active
- Added: 2026-12-17
- GnollHack version: 3.59 (459)
- Component: Android OS
- Package: Android
- Defective version: Samsung One UI on Android 14 (Galaxy A52s, A528BXXSBGYI3); other Samsung models and versions unknown
- Platforms: Android
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-12-17
- Code: `win/win32/xpl/GnollHackX/GnollHackX.Android/PlatformServiceAndroid.cs` (`PlatformServiceAndroid.GetDisplayCornerInfo`); `win/win32/xpl/GnollHackX/GnollHackX.Android/PlatformServiceAndroid.cs` (`PlatformServiceAndroid.GetEstimatedCornerInfo`)
- Remove when: Every Samsung device GnollHack supports reports its corners through `WindowInsets.getRoundedCorner`, and Verify removal passes.

**Symptom.** The bottom bar's outermost labels and the corners of the HUD are cut by the
display's rounded corners although "Avoid Rounded Corners" is on; the setting's description
popup says the device reports no rounded corners.

**Cause.** The firmware leaves `rounded_corner_radius` and its top and bottom variants at 0 dp
(with 32 px adjustments), so `WindowInsets.getRoundedCorner` reports radius 0 at all four
corners, and `config_mainDisplayShape` is a generic path that does not match the display. Seen
over adb on a Galaxy A52s (Android 14); a Qt forum report describes the same on a Galaxy A15.
Samsung has no public issue tracker.

**Workaround.** When no corner is reported, and on Android 11, which has no corner API,
`GetDisplayCornerInfo` places a circle of `GHScreenCorners.EstimatedCornerRadiusDp` at each
corner of the display. `GetEstimatedCornerInfo` reads the display from `MaximumWindowMetrics`,
scales it into the views' coordinate space when Samsung's game scaling puts the window metrics
in a different one, converts it into the window's coordinates and marks the corners
estimated; the Settings popup then says the radius is assumed. With Debug Logging on, each new
estimate is written to the app log as an "Estimated corners" line with the raw values.

**Verify removal.** On a Samsung device, with the switch on:
- Open Settings, tap "Avoid Rounded Corners" and read the popup. If it reports a radius rather
  than assuming one, the firmware reports corners, and the fallback is no longer reached there.
- Then delete the fallback, build, and confirm the bottom bar's labels are still fully visible.

Checks:
- 2026-12-17 | Galaxy A52s, Android 14 (A528BXXSBGYI3), GnollHack 3.59 (459) | unverified | Seen over adb: all four reported radii are 0. Device check M1 of follow-up A pending.

## WA-ANDROID-0003: Samsung Keyboard floats a language bubble over a focused field with a physical keyboard

- Status: active
- Added: 2026-12-19
- GnollHack version: 3.61 (461)
- Component: Android OS
- Package: Android
- Defective version: Samsung Keyboard on One UI (Galaxy A52s class); version unknown
- Platforms: Android
- Upstream issue: none
- Upstream status when added: not-needed
- Upstream status: not-needed
- Last checked: 2026-12-19
- Code: `win/win32/xpl/GnollHackX/GnollHackX/Pages/MainScreen/KeyBindingsPage.xaml.cs` (`KeyBindingsPage.ApplySoftInputPolicy`)
- Remove when: never (vendor design); remove if the page's text fields stop requesting the soft input another way, and Verify removal passes.

**Symptom.** With a physical keyboard connected, focusing the Key Bindings page's search box shows a
round bubble with the input language ("US") floating over the page until the box loses the focus.

**Cause.** The bubble is part of Samsung Keyboard's UI for physical keyboards. It appears when an
app asks for the on-screen keyboard; an `EditText` asks on every focus while `ShowSoftInputOnFocus`
is true, which is the default. Samsung documents no way for an app to hide it.

**Workaround.** `ApplySoftInputPolicy` sets `ShowSoftInputOnFocus` to false on the page's text fields
while `GHApp.IsKeyboardConnected` is true, and back to true otherwise, at handler connection and on
each focus and unfocus. When it turns the soft input back on for a field that already has the focus,
it requests the on-screen keyboard directly.

**Verify removal.** On a Samsung phone with Samsung Keyboard as the input method and a Bluetooth
keyboard connected: make `ApplySoftInputPolicy` return at once, build, open Settings, press Edit on
the Key Bindings row and tap the search box. If no bubble appears, the workaround is no longer needed.

Checks:
- 2026-12-19 | Samsung phone (Galaxy A52s class), Android version unknown, GnollHack 3.61 (461) | unverified | Device check M2 of key_bindings_android_text_fields pending.
