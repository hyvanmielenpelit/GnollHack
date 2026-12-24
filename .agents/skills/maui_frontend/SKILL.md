---
name: maui_frontend
description: Guidelines for working on the C# .NET MAUI mobile and desktop frontend client (GnollHackM), SkiaSharp game rendering, XAML page layouts, FMOD audio integration, and the P/Invoke native bridge.
---

# MAUI Frontend

GnollHack's graphical client is a .NET MAUI application targeting Android, iOS, and Windows Desktop (WinUI 3), on the CoreCLR runtime on every platform.

## Critical Rules
- **UI Thread Safety**: All UI updates must be marshaled to the main thread via `MainThread.BeginInvokeOnMainThread()`.
- **Do NOT block the UI Thread**: Long-running native calls or file I/O must run asynchronously.
- **Cross-Platform XAML**: Use `OnPlatform` in XAML to handle differences between iOS/Android/Windows.
- **Every setting has a description**: adding a row to the Settings page, or renaming one, is not finished until `_settingDescriptions` in `SettingsPage.xaml.cs` has an entry whose key is exactly the row's label text. Nothing fails when it is missing: the build passes, and the label silently has no tooltip and no info popup. See [Adding or Renaming a Setting](#adding-or-renaming-a-setting).
- **Workarounds are registered**: a workaround for a MAUI, SkiaSharp, WinUI, Avalonia, Android or iOS defect gets a `WORKAROUND(WA-...)` tag and an entry in `DEVEL/workarounds/` in the same change. See `client_workarounds`.
- **Gamepad code is shared**: `GnollHackX/Gamepad/`, `Radial/` and the pages' controller navigation compile into every flavor and run in all of them: the Avalonia, WinUI 3, Android and iOS builds. A build proves only that they compile. Which device tests such a change is in `client_gamepad_testing`.
- **XAML `WidthRequest` / `HeightRequest` → `MaximumWidthRequest` / `MaximumHeightRequest` Convention**:

  > [!CAUTION]
  > **This is one of the most common XAML errors.** Getting this wrong causes either compilation failures or layout bugs that are hard to track down. Read this carefully.

  In GnollHackX XAML (the Xamarin source files), the `makedefsdroid` build tool converts attributes with **exactly two spaces before `=`** into their `Maximum` counterparts for GnollHackM (MAUI). Specifically:
  - `WidthRequest  =` (two spaces) → `MaximumWidthRequest=` in GnollHackM
  - `HeightRequest  =` (two spaces) → `MaximumHeightRequest=` in GnollHackM

  **There are two equally critical mistakes to avoid:**

  | ❌ WRONG (in GnollHackX XAML) | Why It's Wrong | ✅ CORRECT (in GnollHackX XAML) |
  |------|------|------|
  | `MaximumWidthRequest="400"` | Does NOT exist in Xamarin.Forms — **will not compile** | `WidthRequest  ="400"` (two spaces before `=`) |
  | `MaximumHeightRequest="300"` | Does NOT exist in Xamarin.Forms — **will not compile** | `HeightRequest  ="300"` (two spaces before `=`) |
  | `WidthRequest="400"` (when you want Maximum) | Produces plain `WidthRequest` in GnollHackM — **elements become overly wide** | `WidthRequest  ="400"` (two spaces before `=`) |
  | `HeightRequest="300"` (when you want Maximum) | Produces plain `HeightRequest` in GnollHackM — **elements become overly tall** | `HeightRequest  ="300"` (two spaces before `=`) |

  **When to use each form:**
  - Use `WidthRequest="..."` (no extra spaces, standard `=`) when you genuinely want a **fixed `WidthRequest`** on both Xamarin and MAUI sides.
  - Use `WidthRequest  ="..."` (two spaces before `=`) when you want `MaximumWidthRequest` on the MAUI side. This is the **only** way to achieve `MaximumWidthRequest` in GnollHackM.

  > [!IMPORTANT]
  > **Four files are exempt.** The conversion is declared per file in
  > `makedefsdroid.vcxproj`, and it is applied in 29 of the 33 blocks. These four
  > do **not** get it:
  >
  > - `Controls/CustomImageButton.xaml`
  > - `Controls/LabeledImageButton.xaml`
  > - `Controls/SimpleImageButton.xaml`
  > - `Controls/SwitchableCanvasView.xaml`
  >
  > Writing `WidthRequest  ="400"` in one of those four leaves the literal
  > two-space attribute in the generated MAUI XAML, which does not compile. Use
  > the plain `WidthRequest="400"` form there, or add the replacement to that
  > file's block in `makedefsdroid.vcxproj`. (`Controls/RowImageButton.xaml` and
  > `Controls/MessagePopupView.xaml` **do** get the conversion — it is not simply
  > "controls are excluded".)

- **`HorizontalOptions  =` is the same kind of trap**: in files whose block includes it, `HorizontalOptions  ="Center"` (two spaces) is rewritten to `HorizontalOptions="Fill"` for MAUI. Use the plain one-space form unless you specifically want that MAUI-side override.

- **`CornerRadius ="0"` (a space before `=`) gives a `Border` with no stroke**: a `<Frame>` written with it becomes a MAUI `<Border>` with `StrokeThickness="0" StrokeShape="Rectangle"`, while the plain `CornerRadius="0"` gives `StrokeThickness="1"`. Use it for a full-screen overlay that must not show a 1-pixel edge, such as `FadeFrame` and `FadeFrameAtStart` on `GamePage.xaml`. Only the 16 blocks that convert `<Frame>` → `<Border>` include this rule; in any other file the spaced form passes through unchanged.

## XAML Pipeline: GnollHackX → makedefsdroid → GnollHackM

> **⚠️ CRITICAL**: The **page and control** XAML files in `GnollHackM/` are **auto-generated** — do NOT edit them directly.
> 
> *Note: Although auto-generated, these `.xaml` files are currently checked into the repository for ease of use. This is expected behavior for the time being.*

**Scope**: 33 files are generated — 7 controls and 26 pages. The app-level XAML
in `GnollHackM` is **not** generated, has no GnollHackX source, and is edited
directly in `GnollHackM`:

- `App.xaml`
- `AppShell.xaml`
- `Resources/Styles/Colors.xaml`
- `Resources/Styles/Styles.xaml`

The **source of truth** for the page and control XAML is the legacy Xamarin project at `win/win32/xpl/GnollHackX/GnollHackX/`. A build tool called `makedefsdroid` transforms these into MAUI-compatible XAML and copies them to `GnollHackM/`. This means:

1. **Always edit XAML in `GnollHackX/GnollHackX/`** (e.g., `Pages/MainScreen/SettingsPage.xaml`)
2. **Code-behind (`.xaml.cs`) files** are shared via `<Compile Include>` file-linking and can be edited directly — they are the same physical file for both projects
3. **After modifying any XAML**, the MAUI XAML in GnollHackM must be regenerated. The agent should attempt this itself by building the `makedefsdroid` project (see below). If `x:Name` elements were added or removed, the code-behind `.g.cs` files for GnollHackM also need regeneration.
4. **Until regeneration happens**, GnollHackM builds will fail with `CS0103: The name 'ElementName' does not exist in the current context` for any newly added `x:Name` references

### What to do after modifying XAML

The XAML conversion is performed by MSBuild targets in the `makedefsdroid` project (`win/win32/vs/makedefsdroid.vcxproj`). Note that `makedefsdroid.vcxproj` is configured as a Linux C++ cross-compilation project (`<ApplicationType>Linux</ApplicationType>`), so building it also triggers a remote compile in WSL and generally wants the WSL SSH service running (`sudo service ssh start`).

> **The XAML transform itself does not need WSL.** It is declared as
> `InitialTargets="InitialBuild"` on the project, so MSBuild runs it on *every*
> invocation, before anything else, whatever `/t:` target you ask for. It is pure
> Windows MSBuild (`WriteLinesToFile` with string replacements). If the WSL
> compile afterwards fails, **the XAML has usually already been written** — check
> the timestamps of the generated files in `GnollHackM/` before concluding the
> regeneration did not happen.

**First, try to regenerate the MAUI XAML yourself** by building this project:

```powershell
# Ensure WSL SSH service is running first
# Locate MSBuild via vswhere (msbuild is not on the default PowerShell PATH)
$msbuild = & "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -requires Microsoft.Component.MSBuild -find MSBuild\**\Bin\MSBuild.exe
& $msbuild win/win32/vs/makedefsdroid.vcxproj /t:Build /p:Configuration=Debug /p:Platform=x64
```

This runs the `InitialBuild` target which transforms all GnollHackX XAML files into MAUI-compatible XAML in `GnollHackM/`.

**Only if the build fails** (e.g., missing Linux/WSL build tools, SSH connection refused, MSBuild not found), fall back to asking the user:

> "I've modified the XAML in GnollHackX but was unable to regenerate the MAUI XAML automatically. Could you please build the `makedefsdroid` project (or the GnollHackX solution) so that the MAUI XAML for GnollHackM is regenerated?"

### What makedefsdroid converts

- Xamarin.Forms namespaces → .NET MAUI namespaces (`http://xamarin.com/schemas/2014/forms` → `http://schemas.microsoft.com/dotnet/2021/maui`)
- `GnollHackX`, `GnollHackX.Controls`, `GnollHackX.Pages.MainScreen` → `GnollHackM`
- `SkiaSharp.Views.Forms` → `SkiaSharp.Views.Maui.Controls`
- `WidthRequest  =` (two spaces) → `MaximumWidthRequest=` (**never write `MaximumWidthRequest` directly in GnollHackX!**)
- `HeightRequest  =` (two spaces) → `MaximumHeightRequest=` (**never write `MaximumHeightRequest` directly in GnollHackX!**)
- `WidthRequest=` (no extra spaces) is **NOT converted** — it stays as `WidthRequest=` in GnollHackM. Only use this form when you actually want a plain `WidthRequest`, not a `MaximumWidthRequest`.
- `HorizontalOptions  ="Center"` (two spaces) → `HorizontalOptions="Fill"`
- `<Frame>` → `<Border>`, `BorderColor="Black"` → `Stroke="Black" Padding="12,12"`, `CornerRadius="10"` → `StrokeThickness="1" StrokeShape="RoundRectangle 10,10,10,10"`, `CornerRadius="0"` → `StrokeThickness="1" StrokeShape="Rectangle"`, `CornerRadius ="0"` (space before `=`) → `StrokeThickness="0" StrokeShape="Rectangle"` (a borderless fade frame)
- `UseVaryingBackgroundImages ="False"` → `UseVaryingBackgroundImages ="True"`
- strips the `<ContentPage.Content>`, `<ContentView.Content>`, and `<gnh:CustomModalPage.Content>` wrapper elements

### The transform is a per-file hardcoded list

> [!CAUTION]
> `InitialBuild` contains **one `<PropertyGroup>` + `<WriteLinesToFile>` block per
> XAML file** — 33 of them — each naming its own input, output, and replacement
> chain. There is no wildcard and no shared rule set.

Two consequences:

1. **A new XAML page or control in `GnollHackX` produces no MAUI output until you
   add a block for it.** The `GnollHackM` build will then fail on the missing
   file, or silently keep using a stale copy if one is already checked in.
2. **The replacement chains differ between files.** Only 26 of 30 blocks convert
   `WidthRequest  =`; only about half convert `<Frame>` → `<Border>`. Before
   relying on a conversion in a particular file, read that file's block.

To add a new page, copy an existing block in `makedefsdroid.vcxproj` and adjust
the input/output paths and the replacement chain. The shape is:

```xml
<PropertyGroup>
    <InputFile>$(XamarinStartScreenDir)MyNewPage.xaml</InputFile>
    <OutputFile>$(MauiMainDir)MyNewPage.xaml</OutputFile>
</PropertyGroup>
<WriteLinesToFile
    File="$(OutputFile)"
    Overwrite="true"
    Lines="$([System.IO.File]::ReadAllText($(InputFile)).Replace(...))" />
```

Pick the replacement chain from an existing page with the same needs rather than
inventing one — the `.Replace(...)` arguments are XML-escaped (`%3C` for `&lt;`,
`%22` for `&quot;`), and copying a working chain avoids escaping mistakes.
Remember `makedefsdroid.vcxproj` is an MSBuild file: **2-space indentation**.

## Project Structure
- **`GnollHackM`**: The MAUI application project (Entry point).
- **`GnollHackX`**: Shared code project containing Views, Pages, and Services.
- **`libshare`**: The native C bridge that interfaces with the GnollHack C core.

| Component | Path | Purpose |
|-----------|------|----------|
| **GnollHackM** | [win/win32/xpl/GnollHackM/](../../../win/win32/xpl/GnollHackM) | .NET MAUI application project. Contains XAML pages, platform-specific code, and the `.csproj`. |
| **GnollHackX** (shared code) | [win/win32/xpl/GnollHackX/GnollHackX/](../../../win/win32/xpl/GnollHackX/GnollHackX) | 70+ shared C# files: game logic, rendering, constants, controls. Compiled into GnollHackM via `<Compile Include>` file-linking (NOT project references). |
| **GnollHackX.Android** (platform) | [win/win32/xpl/GnollHackX/GnollHackX.Android/](../../../win/win32/xpl/GnollHackX/GnollHackX.Android) | Android platform service. [PlatformServiceAndroid.cs](../../../win/win32/xpl/GnollHackX/GnollHackX.Android/PlatformServiceAndroid.cs) is file-linked into GnollHackM via a `<Compile Include>` entry inside the `-android` `ItemGroup` (grep the `.csproj` for the filename — do not rely on a line number, the file is reorganised often). Uses `Xamarin.Google.Android.Play.Core` for Google Play Store in-app reviews (`IReviewManager`, `ReviewManagerFactory`, `ReviewInfo`). |
| **GnollHackX.iOS** (platform) | [win/win32/xpl/GnollHackX/GnollHackX.iOS/](../../../win/win32/xpl/GnollHackX/GnollHackX.iOS) | iOS platform service. [PlatformServiceiOS.cs](../../../win/win32/xpl/GnollHackX/GnollHackX.iOS/PlatformServiceiOS.cs) and [GHUIApplication.cs](../../../win/win32/xpl/GnollHackX/GnollHackX.iOS/GHUIApplication.cs) are file-linked into GnollHackM (inside the `-ios` ItemGroup). |
| **GnollHackX.Common** | [win/win32/xpl/GnollHackX/GnollHackX.Common/](../../../win/win32/xpl/GnollHackX/GnollHackX.Common) | Contains ONLY [GnollHackService.cs](../../../win/win32/xpl/GnollHackX/GnollHackX.Common/GnollHackService.cs) — the P/Invoke bridge to native code. File-linked into GnollHackM. |
| **GnollHackX.FMOD** | [win/win32/xpl/GnollHackX/GnollHackX.FMOD/](../../../win/win32/xpl/GnollHackX/GnollHackX.FMOD) | FMOD SDK C# wrappers for audio playback. File-linked into GnollHackM. |
| **libshare** (C side) | [win/win32/xpl/libshare/](../../../win/win32/xpl/libshare) | Native C bridge code (gnhapi.h, callback.h, libproc.c). |

> **Important:** Because GnollHackM uses `<Compile Include>` file-linking (not project references), NuGet packages required by file-linked code must be declared in `GnollHackM.csproj` — not in a separate project. When evaluating whether a NuGet package is used, always search `GnollHackX.*` source directories, not just `GnollHackM/`.

---

## Key Shared C# Classes

| File | Size | Purpose |
|------|------|----------|
| [GHApp.cs](../../../win/win32/xpl/GnollHackX/GnollHackX/GHApp.cs) | 633KB | **Central application logic.** Static class managing app state, initialization, fonts, resources, platform services, game lifecycle. |
| [GHGame.cs](../../../win/win32/xpl/GnollHackX/GnollHackX/GHGame.cs) | 10KB | Manages individual game instances. Handles native callback dispatch, game threading, request/response queuing. A partial class: most callbacks are in `GHGame.*.cs` beside it, by subject (`GuiCommands`, `Replay`, `Map`, `Sounds`, `Windows`, `Menu`, `Input`, `Timers`, `Effects`, `Status`, `ContextMenu`, `Messages`, `Requests`, `StartGame`, `Dummies`). |
| [GHConstants.cs](../../../win/win32/xpl/GnollHackX/GnollHackX/GHConstants.cs) | 114KB | All shared constants — critical reference for any feature work. |
| [GHWindow.cs](../../../win/win32/xpl/GnollHackX/GnollHackX/GHWindow.cs) | 28KB | Window abstraction matching NetHack's window types (NHW_MESSAGE, NHW_MAP, NHW_MENU, NHW_TEXT). |
| [UIUtils.cs](../../../win/win32/xpl/GnollHackX/GnollHackX/UIUtils.cs) | 86KB | UI utility functions for layout, scaling, text rendering. |
| [IGnollHackService.cs](../../../win/win32/xpl/GnollHackX/GnollHackX/IGnollHackService.cs) | 4KB | Interface contract for native interop (37 methods: init, tile data, animation, version, game control). |
| [IFmodService.cs](../../../win/win32/xpl/GnollHackX/GnollHackX/IFmodService.cs) | 3KB | Interface for FMOD audio service. |

---

## Rendering Architecture: SkiaSharp

The entire game dungeon is rendered using **SkiaSharp** via custom canvas views (check `GnollHackM.csproj` for the current version — note there is a conditional version selection via the `SKIASHARP_3119` preprocessor flag):

* `SwitchableCanvasView` wraps `SKCanvasView` — the primary game rendering surface
* The main canvas's `PaintSurface` handler is in `GamePage.MapCanvas.cs`, and the frame it paints, `PaintMainGamePage`, in `GamePage.PaintMainGamePage.cs`
* Touch, mouse wheel, and pointer events are handled directly on the canvas
* Custom controls like `CustomLabel` also use `SKCanvasView` for SkiaSharp-based text rendering
* SkiaSharp is registered in [MauiProgram.cs](../../../win/win32/xpl/GnollHackM/MauiProgram.cs) via `.UseSkiaSharp()`

---

## Native Interop Bridge

### PlatformConstants (per-platform DLL names)

| Platform | DLL Name | Library Name | Linking |
|----------|----------|--------------|----------|
| iOS | `__Internal` | `gnollhackios` | Static linking (`.a` archive) |
| Android | `libgnollhackdroid.so` | `gnollhackdroid` | Dynamic loading via `JavaSystem.LoadLibrary()` |
| Windows | `gnollhackwin.dll` | `gnollhackwin` | Dynamic loading (MauiAsset) |
| Avalonia Linux | `libgnollhacklinux.so` | `gnollhacklinux` | Dynamic loading from the application directory |
| Avalonia macOS | `libgnollhackmac.dylib` | `gnollhackmac` | Dynamic loading from the application directory |

Defined in the `PlatformConstants` class of [GnollHackService.cs](../../../win/win32/xpl/GnollHackX/GnollHackX.Common/GnollHackService.cs).

### RunGnollHack P/Invoke

The main entry point is a single massive P/Invoke function `RunGnollHack()` accepting ~70 callback delegates:

```csharp
[DllImport(PlatformConstants.dll)]
public static extern int RunGnollHack(
    string gnhdir,
    string cmdlineargs,
    // ... run flags, window caps ...
    InitWindowsCallback callback_init_nhwindows,
#if GNH_MAUI
    delegate* unmanaged[Stdcall]<int, int, int, int, int, int, int, ulong, IntPtr, void> callback_print_glyph,
#else
    PrintGlyphCallback callback_print_glyph,
#endif
    // ... 60+ more callbacks ...
);
```

Callback categories: window management, input handling, display/glyph rendering, menu system, sound/music playback, animation control, status updates, data transfer.

**Hot callbacks are function pointers.** Under `GNH_MAUI` (MAUI and Avalonia), sixteen slots that the engine calls per map cell, object, status field, input, sound or game end take `delegate* unmanaged[Stdcall]<...>` pointers to static `[UnmanagedCallersOnly]` trampolines in `GnollHackService` (`NativePrintGlyph`, `NativePlayImmediateSound`, `NativeExitHack` and the others), which forward to the `GHGame.ClientCallback_*` methods through the static `_callbackGame`. ReadyToRun precompiles them; a delegate's reverse stub is generated at run time, and iOS, which has no JIT, interprets it on every call. The legacy Xamarin projects keep the delegates in the `#else` branches. Each trampoline catches exceptions, because an exception escaping an `[UnmanagedCallersOnly]` method terminates the process outside Windows, and reports only the first failure of each game. `NativeExitHack` clears `_callbackGame`, because `RunGnollHack` cannot be relied on to return: after `exit_hack` the engine thread returns from it only on Linux, and only when the game ends in the engine's own call stack; otherwise it ends inside native code. Changing one of these callbacks means keeping four places in step: the C typedef in `win/win32/xpl/libshare/callback.h`, the delegate in `GHDelegates.cs`, the function pointer type in `RunGnollHack`, and the trampoline. The compiler checks the last two against each other; nothing checks them against C.

### Replay Compatibility

Replays (`.gnhrec`) record these callbacks and play them back without running the engine. Changing a recorded callback's signature or the meaning of its arguments, `RecordedFunctionID`, or the replay reader in `GHApp.PlayReplay` so that older replays no longer play correctly sets `GHConstants.ReplayVersionCompatibility` in [GHConstants.cs](../../../win/win32/xpl/GnollHackX/GnollHackX/GHConstants.cs), the source of truth for the replay floor, to the new engine version (`0xMMmmPPee`, `EDITLEVEL` in hex). `VERSION_COMPATIBILITY` in `include/patchlevel.h` covers saved games, bones and level files only, and is left alone unless the save format changed too.

---

## XAML Pages

### Primary Pages

| Page | Size | Purpose |
|------|------|----------|
| [MainPage.xaml](../../../win/win32/xpl/GnollHackM/MainPage.xaml) | 32KB | Start screen: logo animation, role/mode selection, start/resume buttons. Uses fonts "ARChristy" and "Diablo". |
| [GamePage.xaml](../../../win/win32/xpl/GnollHackM/GamePage.xaml) | 53KB | Active gameplay: SkiaSharp canvas, command button grids, status overlays, message filter. |
| [SettingsPage.xaml](../../../win/win32/xpl/GnollHackM/SettingsPage.xaml) | 141KB | Comprehensive settings: graphics, sound volumes, keybindings, debug flags. |
| [GameMenuPage.xaml](../../../win/win32/xpl/GnollHackM/GameMenuPage.xaml) | 6KB | In-game menu overlay. |

### Other Pages (32 generated XAML files in total)
AboutPage, AchievementsDisplayPage, AchievementsPage, DisplayFilePage, EditorPage, ImportExportPage, LibraryPage, MusicPage, NamePage, OraclePage, OutRipPage, OverseerPage, PerformanceSuitePage, ReplayPage, ResetPage, SaveTransferPage, SnapshotPage, TopScorePage, VaultPage, VersionPage, WikiPage.

### Custom Controls
`SwitchableCanvasView`, `OverlayCanvasView`, `LabeledImageButton`, `SimpleImageButton`, `CustomImageButton`, `RowImageButton`, `MeasurableGrid`, `MeasurableStackLayout`, `CustomLabel`, `GHCachedImage`, `ImageCarousel`.

---

## Adding or Renaming a Setting

A setting on the Settings page has all of these parts. The compiler catches a missing one only for the XAML names, so go
through the list.

1. **State** in `GHApp.cs`: a static field with the default, and a property that uses `Interlocked`.
2. **Load** the preference with the same default, at startup, beside the settings of its section.
3. **The row** in the **GnollHackX** `SettingsPage.xaml`, with an `x:Name` on the label and the control. Regenerate the MAUI
   XAML afterward.
4. **`SettingsPage.xaml.cs`**: show the current value when the page opens, and store it in `GHApp` and `Preferences` when the
   page saves.
5. **The description**, in the `_settingDescriptions` dictionary at the top of `SettingsPage.xaml.cs`. **Do not skip this.**
   - The **key is the label's text**, letter for letter, without the leading spaces that indent some labels. When a label is
     renamed, rename the key too.
   - The value is a short **tooltip** and a longer **description**, which a click or tap on the label shows. Say what On and
     Off do, in the form the neighboring entries use, and when the setting has no effect: only in landscape, only with a
     controller, only while another setting is on.
   - The label needs the font size of the other setting labels, or `SetupSettingLabels` ignores it.
   - When the change makes another setting's description incomplete, update that one as well.
6. **A setting that depends on another** is disabled with a gray label while the other is off, and keeps its value.
7. **The wiki's `Settings.md`** lists every setting. It is another repository, so hand that step over.

To check step 5, search `SettingsPage.xaml.cs` for the label text in quotes: it must be a key of the dictionary.

---

## Threading Model

The C game engine runs on a **background thread**. Native callbacks arrive on that thread.

**Rule:** All UI updates in callback handlers must be marshalled to the main thread:

```csharp
MainThread.BeginInvokeOnMainThread(() =>
{
    // Safe to update XAML controls or invalidate canvas here
});
```

This pattern is used throughout the codebase.

---

## FMOD Audio Integration

* Full FMOD Studio SDK integration for music, ambient sounds, effects, and voiceovers
* C# wrappers in `GnollHackX.FMOD/`: `fmod.cs`, `fmod_studio.cs`, `FMODService.cs`
* `IFmodService` interface for platform-independent audio API
* Android: initialized via `FmodService.AndroidInit()` in `MainApplication` constructor
* Native sound banks stored per-platform under `Platforms/{platform}/banks/`
* ~10 sound-related callbacks in the `RunGnollHack` P/Invoke

---

## Additional Integrations

| Integration | Package | Purpose |
|-------------|---------|----------|
| Crash reporting | Sentry.Maui | Error tracking on all platforms |
| Cloud storage | Azure.Storage.Blobs | Cloud save/import/export |
| JSON | Newtonsoft.Json + System.Text.Json | Data serialization |
| Play Store reviews | Xamarin.Google.Android.Play.Core | Google Play in-app review flow (Android only). Used by file-linked [PlatformServiceAndroid.cs](../../../win/win32/xpl/GnollHackX/GnollHackX.Android/PlatformServiceAndroid.cs) via `IReviewManager` / `ReviewManagerFactory`. |

> **Note:** Refer to [GnollHackM.csproj](../../../win/win32/xpl/GnollHackM/GnollHackM.csproj) for current NuGet package versions. Do not hardcode version numbers in this skill.

---

## Platform Bootstrap

| Platform | Entry Point | Key Setup |
|----------|-------------|------------|
| Android | [MainApplication.cs](../../../win/win32/xpl/GnollHackM/Platforms/Android/MainApplication.cs) | Loads native `.so` via `JavaSystem.LoadLibrary()`, initializes FMOD |
| iOS | [Program.cs](../../../win/win32/xpl/GnollHackM/Platforms/iOS/Program.cs) | Calls `LibTest()` to verify static link, launches UIApplication |
| Windows | [App.xaml.cs](../../../win/win32/xpl/GnollHackM/Platforms/Windows/App.xaml.cs) | WinUI 3 app lifecycle |

All platforms delegate lifecycle to `GHApp.OnStart()`, `GHApp.OnResume()`, `GHApp.OnSleep()` in [App.xaml.cs](../../../win/win32/xpl/GnollHackM/App.xaml.cs).

## SkiaSharp Rendering
- Map and status UI are rendered using SkiaSharp (`SKCanvasView`).
- **`InvalidateSurface()`**: Call this to trigger a redraw of the canvas. Do not call it excessively.

## P/Invoke Bridge (`GnollHackService.cs`)
- All calls to the C engine pass through `GnollHackService`.
- **Delegates**: C# callbacks reach C as the delegate parameters of `RunGnollHack` (for example `callback_init_nhwindows` and `callback_askname`), except the hot slots that are `[UnmanagedCallersOnly]` function pointers under `GNH_MAUI` (see RunGnollHack P/Invoke above).
- **Strings crossing the bridge.** Engine text is UTF-8 on every platform: delegate parameters use `[MarshalAs(GHConstants.GHStringMarshallingType)]`, the `[UnmanagedCallersOnly]` trampolines and returned pointers read it with `GHUtils.PtrToEngineString`, and text written back to the engine uses `Encoding.UTF8`. File paths the engine opens are different: the narrow C runtime reads them in the process ANSI code page, so they stay `[MarshalAs(UnmanagedType.LPStr)]`, and on Windows the wrapper checks `GHWindowsCodePage.CanMarshalPath` first. Both executable manifests (`activeCodePage`) and both appx manifests (`uap8:ActiveCodePage`) set that code page to UTF-8, which works on Windows 10 1903 and later; the Version page's `Code Page:` row shows the code page in effect and the system's own in parentheses (`65001 (S 932)`), and the `ansi_code_page` and `system_code_page` Sentry tags carry the same two values. Engine-text values that remain ANSI, harmless wherever the manifests apply: `monst_info.name` (`ByValTStr` in `GHStructs.cs`), and in the Xamarin build only `PlayImmediateSoundCallback.parameterNames` (`GHDelegates.cs`); under `GNH_MAUI`, `NativePlayImmediateSound` decodes those names as UTF-8.

## Related Skills

- **`build_pipeline`** — Full build process, data pipeline, `makedefs` flags, `makedefsdroid` XAML transformation
- **`maui_threading`** — Thread safety patterns, lock strategies, inter-thread communication
- **`glyph_tile_display`** — Glyph-to-tile rendering pipeline, LayerInfo, MapData double-buffering
- **`nethack_c_core`** — C core engine, `libshare` bridge code
- **`debugging_gnollhack`** — Wizard mode, running the MAUI app locally
- **`client_framework_sources`** — The source of the frameworks under this layer, read at the shipped version
- **`client_workarounds`** — Recording, re-checking and removing workarounds for framework and OS defects
- **`client_gamepad_testing`** — Testing gamepad and controller changes on a Steam Deck
