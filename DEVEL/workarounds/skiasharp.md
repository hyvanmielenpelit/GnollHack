# SkiaSharp Workarounds

- Component: SkiaSharp (SkiaSharp, SkiaSharp.Views.Maui, HarfBuzzSharp) and Skia
- Upstream: https://github.com/mono/SkiaSharp, https://github.com/mono/skia
- ID prefix: WA-SKIASHARP

Entries follow the schema in [README.md](README.md). Append workarounds before the
`<!-- known-issues -->` line if there is one, otherwise at the end of the file, and known
issues at the end of the file. Never renumber or reuse an ID.

<!-- entries -->

## WA-SKIASHARP-0001: SKGLView has no SurfaceView-backed handler on Android

- Status: active
- Added: 2026-10-03 (from git history)
- GnollHack version: 3.22 (422)
- Component: SkiaSharp
- Package: SkiaSharp.Views.Maui.Core
- Defective version: SkiaSharp.Views.Maui.Core 4.152.3
- Platforms: Android
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackM/Platforms/Android/AndroidSKGLViewSurfaceHandler.cs` (`AndroidSKGLViewSurfaceHandler`); `win/win32/xpl/GnollHackM/Platforms/Android/AndroidSKGLViewSurfaceHandler.cs` (`AndroidSKGLViewSurfaceHandler.SurfaceTouchHandler`)
- Remove when: SkiaSharp.Views.Maui offers an SKGLView handler on SKGLSurfaceView with a usable touch handler, GnollHack adopts that release, and Verify removal passes.
- Related: WA-SKIASHARP-0002

**Symptom.** SkiaSharp.Views.Maui's `SKGLViewHandler` on Android always creates an
`SKGLTextureView`, which HWUI composites into the page's window. The map cannot be drawn
on its own SurfaceFlinger layer, which the "Direct GL Draw" setting needs.

**Cause.** The stock handler is hard-wired to `SKGLTextureView`, and SkiaSharp's Android
`SKTouchHandler` is `internal`, so a custom handler cannot reuse it.

**Workaround.** `AndroidSKGLViewSurfaceHandler` is a full `ViewHandler<ISKGLView,
SKGLSurfaceView>` for `MapSurfaceGLView`, registered in `MauiProgram.CreateMauiApp`. Its
`SurfaceTouchHandler` is adapted from SkiaSharp's internal Android touch handler.

**Verify removal.** Remove the handler and its registration, and use the stock handler's
SurfaceView option. Then:
- Build for Android.
- With "Direct GL Draw" on, play and replay a game, and confirm the map draws, takes
  touch and mouse input, and survives backgrounding and returning to the game.

Checks:
- 2026-10-23 | SkiaSharp.Views.Maui.Core 4.153.1 | still-needed | SkiaSharp main still creates SKGLTextureView, and SKTouchHandler is internal.

## WA-SKIASHARP-0002: SKGLSurfaceView keeps its GRContext across EGL contexts

- Status: active
- Added: 2026-10-04 (from git history)
- GnollHack version: 3.22 (422)
- Component: SkiaSharp
- Package: SkiaSharp.Views, SkiaSharp.Views.Maui.Core
- Defective version: SkiaSharp.Views.Maui.Core 4.153.1
- Platforms: Android
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackM/Platforms/Android/AndroidSKGLViewSurfaceHandler.cs` (`AndroidSKGLViewSurfaceHandler.OnPaintSurface`); `win/win32/xpl/GnollHackM/Platforms/Android/AndroidSKGLViewSurfaceHandler.cs` (`AndroidSKGLViewSurfaceHandler.MauiSKGLSurfaceView.OnAttachedToWindow`)
- Remove when: SkiaSharp's `SKGLSurfaceViewRenderer` recreates its GRContext for a new EGL context, GnollHack adopts that release, and Verify removal passes.
- Related: WA-SKIASHARP-0001

**Symptom.** After the map's GLSurfaceView is re-attached to a window or loses its EGL
context, the map can stop drawing correctly.

**Cause.** GLSurfaceView gives a re-attached view a new GL thread and EGL context.
`SKGLSurfaceViewRenderer` creates its GRContext once, in `OnDrawFrame`, and its
`OnSurfaceCreated` is empty, so it keeps using the GRContext of the destroyed context.

**Workaround.** None that repairs it. GnollHack detects the condition and logs it to the
app log and Sentry: `OnPaintSurface` compares the current EGL context with the previous
one, and `MauiSKGLSurfaceView.OnAttachedToWindow` reports a re-attach that kept a
GRContext.

**Verify removal.** Remove both checks. Then:
- Build for Android.
- With "Direct GL Draw" on, leave and re-enter the game page and background the app
  repeatedly, and confirm the map keeps drawing and the new SkiaSharp renderer creates
  a fresh GRContext each time (OnGRContextChanged fires).

Checks:
- 2026-10-23 | SkiaSharp.Views.Maui.Core 4.153.1 | still-needed | SKGLSurfaceViewRenderer.OnSurfaceCreated is still empty on SkiaSharp main.

## WA-SKIASHARP-0003: SKGLView has no Metal-backed handler on iOS

- Status: active
- Added: 2026-07-01 (from git history)
- GnollHack version: 2.145 (387)
- Component: SkiaSharp
- Package: SkiaSharp.Views.Maui.Core
- Defective version: SkiaSharp.Views.Maui.Core 4.148.0
- Platforms: iOS
- Upstream issue: https://github.com/mono/SkiaSharp/issues/4891
- Upstream status when added: unreported
- Upstream status: reported
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackM/Platforms/iOS/iOSSKGLViewMetalHandler.cs` (`iOSSKGLViewMetalHandler`); `win/win32/xpl/GnollHackM/Platforms/iOS/iOSSKGLViewMetalHandler.cs` (`iOSSKGLViewMetalHandler.CustomSKTouchHandler`)
- Remove when: SkiaSharp.Views.Maui ships a Metal-backed SKGLView handler (issue 4891), GnollHack adopts that release, and Verify removal passes.
- Related: WA-SKIASHARP-0004, WA-SKIASHARP-0005

**Symptom.** SkiaSharp.Views.Maui's `SKGLViewHandler` on iOS renders only through the
deprecated OpenGL ES `GLKView`. There is no way to draw an `SKGLView` with Metal, which
the "iOS Metal Rendering" setting needs.

**Cause.** The stock iOS handler is a `ViewHandler<ISKGLView, SKGLView>` over OpenGL ES,
marked obsolete in favor of Metal, and SkiaSharp's Apple `SKTouchHandler` is `internal`.

**Workaround.** `iOSSKGLViewMetalHandler` is a full handler for `MetalGLView` over
GnollHack's own MTKView, registered in `MauiProgram.CreateMauiApp`.
`CustomSKTouchHandler` replaces the internal touch handler.

**Verify removal.** Remove the handler and its registration, and use the stock Metal
handler. Then:
- Build for iOS.
- With "iOS Metal Rendering" on, play a game on a device, and confirm the map draws, takes
  touch input, and survives backgrounding and leaving and re-entering the game.

Checks:
- 2026-10-23 | SkiaSharp.Views.Maui.Core 4.153.1 | still-needed | Issue open; SkiaSharp main's iOS SKGLViewHandler still uses GLKView.

## WA-SKIASHARP-0004: SKMetalView leaks per-frame wrappers and its GRContext

- Status: active
- Added: 2026-10-04 (from git history)
- GnollHack version: 3.22 (422)
- Component: SkiaSharp
- Package: SkiaSharp.Views, SkiaSharp.Views.Maui.Core
- Defective version: SkiaSharp.Views.Maui.Core 4.153.1
- Platforms: iOS
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackM/Platforms/iOS/iOSSKGLViewMetalHandler.cs` (`iOSSKGLViewMetalHandler.GHMetalView`)
- Remove when: SkiaSharp's `SKMetalView` disposes its drawable and texture wrappers each frame and releases its GRContext and command queue, GnollHack adopts that release, and Verify removal passes.
- Related: WA-SKIASHARP-0003

**Symptom.** With `SKMetalView`, frames stall waiting for a free drawable, and the view's
GPU resources outlive it.

**Cause.** `SKMetalView` reads `CurrentDrawable` and its `Texture` without disposing the
managed wrappers, so the layer cannot reuse a drawable that a GC-pending wrapper still
retains. Its per-view GRContext and command queue are never released.

**Workaround.** `GHMetalView` is GnollHack's own MTKView. It disposes every per-frame
wrapper at the end of `Draw`, frees its GRContext in `ReleaseGpuResources` when the
handler disconnects, and disposes its command queue.

**Verify removal.** Base the Metal handler on `SKMetalView` instead of `GHMetalView`.
Then:
- Build for iOS.
- With "iOS Metal Rendering" on, play for several minutes and leave and re-enter the game
  page repeatedly; confirm no frame stalls in the frame-time profiler and that the app's
  memory returns to its baseline after leaving the game.

Checks:
- 2026-10-23 | SkiaSharp.Views.Maui.Core 4.153.1 | still-needed | SKMetalView on SkiaSharp main still leaves CurrentDrawable and its texture undisposed.

## WA-SKIASHARP-0005: Skia uploads whole tile sheets under half the Metal cache limit

- Status: active
- Added: 2026-10-07 (from git history)
- GnollHack version: 3.24 (424)
- Component: SkiaSharp
- Package: SkiaSharp
- Defective version: SkiaSharp 4.153.1
- Platforms: iOS
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-12-03
- Code: `win/win32/xpl/GnollHackX/GnollHackX/GHConstants.cs` (`GHConstants.MaxMetalGPUCacheSize`); `win/win32/xpl/GnollHackX/GnollHackX/Controls/SwitchableCanvasView.xaml.cs` (`SwitchableCanvasView.SetContextResourceCacheLimit`); `win/win32/xpl/GnollHackX/GnollHackX/GHApp.GPU.cs` (`GHApp.ComputeGPUCacheLimits`)
- Remove when: Skia, through a SkiaSharp release GnollHack adopts, uploads only the drawn subsets of a large raster image regardless of the cache limit, or exposes a way to force that, and Verify removal passes.
- Related: WA-SKIASHARP-0003

**Symptom.** With Metal rendering and a large GPU cache, the game slows down and iOS
terminates it for memory.

**Cause.** Skia uploads a raster tile sheet to the GPU whole, instead of the per-sprite
subsets drawn, when its decoded bytes are below half the context's GPU cache limit and it
fits the maximum texture size, which every sheet does on Metal. The sheets are 186-192 MB
each.

**Workaround.** Every Metal GRContext's cache limit is capped at 256 MB, below twice the
smallest sheet's bytes, so Skia keeps uploading subsets. The cap applies to the levels
offered in settings and to every limit set on a context.

**Verify removal.** Raise `MaxMetalGPUCacheSize` above twice the largest sheet's bytes.
Then:
- Build for iOS.
- With "iOS Metal Rendering" on and the largest GPU cache level, play on a device with
  little memory, and confirm the game is not terminated and the frame rate matches the
  256 MB setting.

Checks:
- 2026-10-23 | SkiaSharp 4.153.1 | unverified | No upstream report; Skia's tiling heuristic not re-read.
- 2026-11-15 | SkiaSharp 4.156.1 | still-needed | Not re-tested on a device. TiledTextureUtils at Skia d1717dc22e (4.156.0) still uploads an image whole when its bytes are below half the cache limit (`bmpSize < cacheSize / 2`); 4.156.1's Skia (712ea09715) leaves the file unchanged.
- 2026-12-03 | SkiaSharp 4.159.0 | still-needed | Not re-tested on a device. TiledTextureUtils is unchanged between 4.158.0's Skia (b4574ecb9b) and 4.159.0's (b2cfee470d, m159), and still has `bmpSize < cacheSize / 2`.

## WA-SKIASHARP-0006: ClipRect sometimes malfunctions on iOS SKGLView

- Status: active
- Added: 2025-07-29 (from git history)
- GnollHack version: 2.62 (285)
- Component: SkiaSharp
- Package: SkiaSharp, SkiaSharp.Views.Maui.Core
- Defective version: SkiaSharp 3.116.1
- Platforms: iOS
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackX/GnollHackX/Pages/Game/GamePage.PaintMap.cs` (`GamePage.DrawExtendedStatusBar`)
- Remove when: ClipRect is shown to work on iOS SKGLView with the SkiaSharp release GnollHack uses, and Verify removal passes.

**Symptom.** On iOS with the OpenGL ES `SKGLView`, the clip rectangle applied to the
extended status screen's scrolling text sometimes malfunctions.

**Cause.** Unknown. Seen only on iOS with `SKGLView`.

**Workaround.** The `canvas.ClipRect(cliprect)` call in `DrawExtendedStatusBar` is
commented out. The scrolling text is bounded by the computed rectangle alone.

**Verify removal.** Restore the `ClipRect` call. Then:
- Build for iOS.
- With OpenGL ES rendering, open the extended status screen repeatedly and scroll it,
  and confirm the text is clipped correctly every time.

Checks:
- 2026-10-23 | SkiaSharp 4.153.1 | unverified | Not re-tested; no upstream report found.

## WA-SKIASHARP-0007: SkiaSharp's Windows touch handler is internal and reads every WinRT object

- Status: active
- Added: 2026-10-04 (from git history)
- GnollHack version: 3.22 (422)
- Component: SkiaSharp
- Package: SkiaSharp.Views.Maui.Core
- Defective version: SkiaSharp.Views.Maui.Core 4.153.1
- Platforms: Windows (MAUI)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackM/Platforms/Windows/WindowsSKGLViewHandler.cs` (`WindowsSKGLViewHandler`); `win/win32/xpl/GnollHackM/Platforms/Windows/WindowsSKCanvasViewHandler.cs` (`WindowsSKCanvasViewHandler`)
- Remove when: SkiaSharp's Windows touch handler reads only what each event needs (or can be replaced through a public API), GnollHack adopts that release, and Verify removal passes.
- Related: WA-WINUI-0003

**Symptom.** Pointer input on SkiaSharp views, hover moves above all, creates many CsWinRT
wrappers per event, each adding GC memory pressure.

**Cause.** SkiaSharp's `internal` Windows `SKTouchHandler` reads `Pointer`, the
`PointerPoint` and its `Properties` on every event, including every hover move, and the
handlers offer no way to substitute another touch handler.

**Workaround.** `WindowsSKGLViewHandler` and `WindowsSKCanvasViewHandler` derive from
SkiaSharp's handlers and remap `EnableTouchEvents` to GnollHack's own
`WindowsTouchHandler`, which reads only what each event needs (WA-WINUI-0003). Both
handlers are registered in `MauiProgram.CreateMauiApp`.

**Verify removal.** Remove the two handlers and their registrations. Then:
- Build for Windows.
- Move the mouse over the map and menus for a minute with the debug dashboard on, and
  confirm the allocation rate and gen2 collections match the custom handlers; confirm
  clicks, drags and touch still work.

Checks:
- 2026-10-23 | SkiaSharp.Views.Maui.Core 4.153.1 | still-needed | SKTouchHandler on SkiaSharp main is still internal and reads Pointer and Properties per event.

## WA-SKIASHARP-0008: SKGLView reports EGL errors while it is being resized

- Status: active
- Added: 2026-04-18 (from git history)
- GnollHack version: 2.124 (364)
- Component: SkiaSharp
- Package: SkiaSharp.Views.Maui.Core
- Defective version: SkiaSharp.Views.Maui.Core 3.119.1
- Platforms: Windows (MAUI)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackX/GnollHackX/Pages/Game/GamePage.xaml.cs` (`GamePage.DoResizeCanvasUpdatePause`)
- Remove when: SkiaSharp's GL view draws without EGL errors during a resize in the release GnollHack uses, and Verify removal passes.

**Symptom.** Drawing to the game's canvases while they are being resized produces EGL
errors, especially on Windows with `SKGLView`.

**Cause.** Unknown. The commit names EGL errors during canvas resizing; on Windows
`SKGLView` renders through ANGLE in SkiaSharp's `SKSwapChainPanel`.

**Workaround.** Every size change sets a resizing flag, cleared 100 ms after the last
change and bounded by a deadline, and the canvas update loops skip invalidation while it
is set. The pause applies on every platform.

**Verify removal.** Make `DoResizeCanvasUpdatePause` a no-op. Then:
- Build for Windows.
- Drag-resize the window continuously during a game and a menu, and confirm no EGL
  errors in the debug output and no black or frozen canvases afterwards.

Checks:
- 2026-10-23 | SkiaSharp.Views.Maui.Core 4.153.1 | unverified | Not re-tested; no upstream report found.

## WA-SKIASHARP-0009: libHarfBuzzSharp binds its own calls to the system HarfBuzz

- Status: active
- Added: 2026-10-20 (from git history)
- GnollHack version: 3.28 (428)
- Component: SkiaSharp
- Package: HarfBuzzSharp.NativeAssets.Linux, SkiaSharp.NativeAssets.Linux
- Defective version: SkiaSharp.NativeAssets.Linux 4.153.1 (HarfBuzzSharp.NativeAssets.Linux version not recorded)
- Platforms: Linux
- Upstream issue: https://github.com/mono/SkiaSharp/issues/3038
- Upstream status when added: reported
- Upstream status: released
- Fixed upstream in: HarfBuzzSharp.NativeAssets.Linux 14.4.0.100 (SkiaSharp 4.156.0), https://github.com/mono/SkiaSharp/pull/5352
- Last checked: 2026-12-03
- Code: `win/win32/xpl/GnollHackM/Platforms/Avalonia/AvaloniaDesktopProgram.cs` (`AvaloniaDesktopProgram.Main`); `win/win32/xpl/GnollHackM/Platforms/Avalonia/AvaloniaDesktopProgram.cs` (`AvaloniaDesktopProgram.PreloadHarfBuzzSharp`)
- Remove when: GnollHack uses a SkiaSharp and HarfBuzzSharp release containing PR 5352, and Verify removal passes.

**Symptom.** On Linux distributions with FreeType 2.14 or later, the game aborts at its
first start, inside HarfBuzz.

**Cause.** libHarfBuzzSharp calls its own exported `hb_*` functions through the PLT.
FreeType 2.14+ loads the system `libharfbuzz.so.0` with `RTLD_GLOBAL` when fontconfig
scans fonts, and a call bound lazily after that resolves to the system HarfBuzz, which
aborts on HarfBuzzSharp's objects.

**Workaround.** `Main` calls `PreloadHarfBuzzSharp` before fontconfig runs. It `dlopen`s
the bundled `libHarfBuzzSharp.so` with `RTLD_NOW`, which binds every call to the bundled
library first; HarfBuzzSharp's own load later gets the same handle.

**Verify removal.** Remove the preload call and method. Then:
- Publish the Linux build.
- Run it on a distribution with FreeType 2.14 or later and the system HarfBuzz installed,
  from a fresh account, and confirm the first start reaches the main menu and text
  renders.

Checks:
- 2026-10-23 | SkiaSharp.NativeAssets.Linux 4.153.1 | still-needed | Fix merged on main 2026-10-17; no release tag contains it (no backport found).
- 2026-11-09 | SkiaSharp.NativeAssets.Linux 4.155.0 | still-needed | PR 5352 (18300df2ab) is not in v4.155.0; the first tag containing it is v4.156.0-rc.1.26553.11, with no stable release yet.
- 2026-11-11 | SkiaSharp.NativeAssets.Linux 4.156.0, HarfBuzzSharp.NativeAssets.Linux 14.2.1.102 | still-needed | v4.156.0 contains PR 5352 (`-Wl,-Bsymbolic-functions` on libHarfBuzzSharp), which ships in HarfBuzzSharp.NativeAssets.Linux 14.4.0.100, not in a SkiaSharp package. GnollHack has no HarfBuzzSharp reference of its own, and Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 brings in 14.2.1.102, which lacks the fix.
- 2026-11-15 | SkiaSharp.NativeAssets.Linux 4.156.1, HarfBuzzSharp.NativeAssets.Linux 14.2.1.102 | still-needed | HarfBuzzSharp.NativeAssets.Linux 14.4.0.101 (SkiaSharp 4.156.1) also contains the fix. Adopting it needs explicit `HarfBuzzSharp` and `HarfBuzzSharp.NativeAssets.Linux` references under `GnhAvalonia`, then Verify removal.
- 2026-11-27 | SkiaSharp.NativeAssets.Linux 4.158.0, HarfBuzzSharp.NativeAssets.Linux 14.2.1.102 | still-needed | HarfBuzzSharp.NativeAssets.Linux 15.0.0 (SkiaSharp 4.158.0) keeps `-Wl,-Bsymbolic-functions` in native/linux/build.cake. No SkiaSharp 4.158.0 package depends on HarfBuzzSharp, so Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 still brings in 14.2.1.102.
- 2026-12-03 | SkiaSharp.NativeAssets.Linux 4.159.0, HarfBuzzSharp.NativeAssets.Linux 14.2.1.102 | still-needed | HarfBuzzSharp.NativeAssets.Linux 15.0.0.100 (SkiaSharp 4.159.0) keeps `-Wl,-Bsymbolic-functions` in native/linux/build.cake, and SkiaSharp.NativeAssets.Linux 4.159.0 still has no HarfBuzzSharp dependency, so Avalonia.Controls.Maui 11.0.0-rc.3.26301.1434 still brings in 14.2.1.102.

## WA-SKIASHARP-0010: Android touch cancel reaches only one pointer

- Status: active
- Added: 2026-09-10 (from git history)
- GnollHack version: 3.15 (415)
- Component: SkiaSharp
- Package: SkiaSharp.Views.Maui.Core
- Defective version: SkiaSharp.Views.Maui.Core 4.151.2
- Platforms: Android
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackX/GnollHackX/Pages/Game/GamePage.MapCanvas.cs` (`SKTouchAction.Cancelled` case in the main canvas touch handler)
- Remove when: SkiaSharp's Android touch handler raises Cancelled for every pointer of a cancelled gesture, GnollHack adopts that release, and Verify removal passes.

**Symptom.** When Android cancels a multi-touch gesture, only one finger is reported as
cancelled. The others stay in GnollHack's touch dictionary as if still pressed, and the
next gesture is misread, for example as a pinch.

**Cause.** SkiaSharp's Android `SKTouchHandler` reads the pointer from `ActionIndex` for
every action except Move, so `ACTION_CANCEL`, which applies to all pointers, produces a
single `Cancelled` event.

**Workaround.** The first `Cancelled` event resets the whole main canvas touch state
(`ResetMainCanvasTouchState`) instead of removing just that pointer.

**Verify removal.** On a SkiaSharp release that claims the fix:
- Make the `Cancelled` case remove only `e.Id` from the touch dictionary.
- Build for Android, start a two-finger pinch on the map, and pull down the notification
  shade mid-gesture to cancel it.
- A following one-finger tap must act as a tap, not as a pinch.

Checks:
- 2026-10-23 | SkiaSharp.Views.Maui.Core 4.153.1 | still-needed | SKTouchHandler at v4.153.1 still uses ActionIndex for Cancel; one issue search found nothing.

## WA-SKIASHARP-0011: SKBlurStyle.Outer paints inside a rounded rectangle

- Status: active
- Added: 2026-10-29
- GnollHack version: 3.32 (432)
- Component: SkiaSharp
- Package: SkiaSharp
- Defective version: SkiaSharp 4.153.1
- Platforms: all
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-12-03
- Code: `win/win32/xpl/GnollHackX/GnollHackX/Gamepad/GHGamepadFocusGlow.cs` (`GHGamepadFocusGlow.DrawRowGlow`)
- Remove when: the SkiaSharp release GnollHack uses draws nothing inside the shape with `SKBlurStyle.Outer` on a rounded rectangle, and Verify removal passes.

**Symptom.** A glow drawn with `SKMaskFilter.CreateBlur(SKBlurStyle.Outer, sigma)` around a
focused menu row paints the glow color inside the row as well: a solid band across a
wide row, or the whole interior.

**Cause.** Unknown. On a raster surface, `SKBlurStyle.Outer` on an `SKRoundRect` fills its
interior. In a scratch app this happened at every size tested on SkiaSharp 4.153.1 and at
some sizes on 3.119.4 (696x68 px with radius 12 was clean there, 696x200 px was not).
Plain rectangles are unaffected. GPU surfaces were not tested.

**Workaround.** The row glow is a `SKBlurStyle.Normal` blur drawn under
`ClipRoundRect(..., SKClipOperation.Difference)`, so only the outside of the row is
painted.

**Verify removal.** On a SkiaSharp release that may fix it:
- In a scratch console app, draw a 696x68 px rounded rectangle with radius 12 using
  `SKMaskFilter.CreateBlur(SKBlurStyle.Outer, 6)` on a transparent raster surface, and read
  the alpha of pixels well inside it (more than two sigmas from the edge). All must be 0.
  Repeat at 200x68, 696x200 and 100x100 px.
- Make `DrawRowGlow` use `SKBlurStyle.Outer` without the clip, build, and open an in-game
  list menu with the gamepad focus shown: the focused row must show no band inside.

Checks:
- 2026-10-29 | SkiaSharp 4.153.1 | still-needed | Reproduced in a scratch app on 4.153.1 and 3.119.4; no issue found in mono/SkiaSharp.
- 2026-11-09 | SkiaSharp 4.155.0 | still-needed | Verify removal's scratch app on a raster surface: interior alpha non-zero at all four sizes. Skia m155's blur code has only an std::array rewrite.
- 2026-11-11 | SkiaSharp 4.156.0 | still-needed | Verify removal's scratch app on a raster surface: interior alpha non-zero at all four sizes.
- 2026-11-15 | SkiaSharp 4.156.1 | still-needed | Same scratch app result with 4.156.1's native library. Its Skia update fixes Ganesh rounded-rectangle geometry only for transformed shapes on GPU surfaces, and leaves the blur code unchanged.
- 2026-12-03 | SkiaSharp 4.159.0 | still-needed | Verify removal's scratch app on a raster surface with native 159.0: interior alpha non-zero at all four sizes, up to 255. Skia m159's SkRRect tolerance removal and CPU blur opacity fix (SkBlurEngine) do not change it.

## WA-SKIASHARP-0012: SKSwapChainPanel cannot choose its Direct3D adapter

- Status: active
- Added: 2026-11-06
- GnollHack version: 3.39 (439)
- Component: SkiaSharp
- Package: SkiaSharp.Views.Maui.Core (SkiaSharp.Views.WinUI)
- Defective version: SkiaSharp.Views.Maui.Core 4.154.0
- Platforms: Windows (MAUI)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-12-03
- Code: `win/win32/xpl/GnollHackM/Platforms/Windows/GHAngleAdapterSelection.cs` (`GHAngleAdapterSelection`); `win/win32/xpl/GnollHackM/Platforms/Windows/WindowsSKGLViewHandler.cs` (`WindowsSKGLViewHandler.CreatePlatformView`); `win/win32/xpl/GnollHackM/App.xaml.cs` (`App`)
- Remove when: SkiaSharp.Views.WinUI lets the app choose the adapter of `SKSwapChainPanel`, the developer modes (`GNOLLHACK_WIN_GPU=dedicated` and `integrated`) choose it through that option, and Verify removal passes.

**Symptom.** On a hybrid-graphics laptop with no per-app Windows graphics preference, the
WinUI 3 version draws the map on the integrated GPU, which can be too slow for it.

Forcing the discrete adapter through this workaround without Windows' High performance setting
is worse. On an MSI Pulse GL66 (Intel UHD Graphics drives the 120 Hz panel, RTX 3050 Ti) the FPS
counter showed 60 while about 20 frames a second reached the screen: the frames were dropped after
the present, and neither the counter nor the performance test saw it. Switching Windows' setting
for the exe between "Let Windows decide" and "High performance" turned the drops on and off every
time. Whether Windows, DWM or the driver drops them is not attributed.

**Cause.** A missing feature. `SKSwapChainPanel`'s `GlesContext` keeps one ANGLE display for
the process in a private static field and creates it, when the first panel loads, with
`eglGetPlatformDisplayEXT(EGL_PLATFORM_ANGLE_ANGLE, EGL_DEFAULT_DISPLAY, ...)` and Direct3D 11
attributes. ANGLE then uses the default adapter, the first one `IDXGIFactory1::EnumAdapters1`
returns: the integrated GPU on most hybrid laptops unless Windows' per-app preference says
High performance. The view takes no adapter or display attributes from the app.

**Workaround.** In auto mode, the default, nothing is pre-initialized: SkiaSharp's ANGLE uses
Windows' first adapter, which follows Windows' per-app setting. To get the discrete GPU there,
an unpackaged build on a hybrid machine writes that setting (`GpuPreference=2;`) once per exe
path when it has none (`GHWindowsGpuPreferenceSetup`, ordinary use of Windows' documented
setting, so not a code site of this entry); the MSIX package keeps the "Multiple GPUs" alert.

`GNOLLHACK_WIN_GPU=dedicated` or `integrated` forces an adapter, for development and for
reproducing the symptom above: `GHAngleAdapterSelection.EnsureSelected`, called after
`GHApp.Initialize` and from `WindowsSKGLViewHandler.CreatePlatformView` while GPU Acceleration is
on, creates and initializes ANGLE's display first, with SkiaSharp's exact attribute list plus the
chosen adapter's LUID (`EGL_PLATFORM_ANGLE_D3D_LUID_HIGH_ANGLE` / `_LOW_ANGLE`, 0x34A0 /
0x34A1). It does nothing when that adapter is already Windows' default. The performance test
reports a forced adapter without Windows' High performance setting as `FORCED_GPU`. ANGLE leaves the LUID out of its display key and applies attributes only
before the first `eglInitialize`, so SkiaSharp's own call returns the same initialized display.
A LUID that matches no adapter makes ANGLE use the default adapter. The read-back of the
display's device and a check at the first paint (`VerifyCurrentDisplay`) log whether SkiaSharp
uses the pre-initialized display. This relies on undocumented ANGLE behavior and on
SkiaSharp's private attribute list: a SkiaSharp or ANGLE upgrade re-runs the probe below.

**Verify removal.** On a SkiaSharp release that lets the app choose the adapter:
- Choose it through that option in the developer modes with `GHWindowsGpuChoice`, and remove the
  pre-initialization.
- On a hybrid laptop, run the performance test in a Release build with Windows' High performance
  setting for the exe: its render adapter must be the discrete GPU.
- Set "Let Windows decide" and start with `GNOLLHACK_WIN_GPU=dedicated`: the render adapter must
  be the discrete GPU, and the report must list `FORCED_GPU`.

To re-check after an upgrade: the probe in
`hyvanmielenpelit/GnollHack/2026-11-06/windows_avalonia_gpu_selection/winui_gpu_selection_research_A_v1.md`
in the plans repository (pre-initialize with a LUID, call `eglGetPlatformDisplayEXT` with
SkiaSharp's attributes, compare the handles and read the device's adapter), run against the
shipped `libEGL.dll` and `libGLESv2.dll`; and on a hybrid laptop the developer log must show
`Windows GPU check: SkiaSharp uses the pre-initialized display`.

Checks:
- 2026-11-06 | SkiaSharp.Views.Maui.Core 4.154.0 | still-needed | GlesContext at v4.154.0 calls eglGetPlatformDisplayEXT with EGL_DEFAULT_DISPLAY only; no adapter option.
- 2026-11-07 | SkiaSharp.Views.Maui.Core 4.154.0 | still-needed | No adapter option at v4.154.0; a probe on the shipped ANGLE (ea1cea778c4a) confirmed that a display pre-initialized with a LUID is returned to SkiaSharp's call on that adapter.
- 2026-11-09 | SkiaSharp.Views.Maui.Core 4.155.0 | still-needed | No adapter option at v4.155.0. GlesContext's EGL calls now take pointers, but the display attribute lists and EGL_DEFAULT_DISPLAY are unchanged; ANGLE is still chromium/6275, with rebuilt DLLs. The probe was not re-run.
- 2026-11-11 | SkiaSharp.Views.Maui.Core 4.156.0 | still-needed | No adapter option at v4.156.0, and the display attribute lists are unchanged. ANGLE moved to chromium/8118 (d39da9a2ab). Run against 4.156.0's libEGL.dll and libGLESv2.dll, the probe got the display pre-initialized with the LUID of the Intel UHD, the RTX 3050 Ti or WARP back from SkiaSharp's call, on that adapter. 4.155.0's DLLs, as a control, gave the same result.
- 2026-11-15 | SkiaSharp.Views.Maui.Core 4.156.1 | still-needed | No managed change at v4.156.1. ANGLE is still chromium/8118 (d39da9a2ab), with rebuilt DLLs; the probe gave the same result on all three adapters.
- 2026-12-01 | SkiaSharp.Views.Maui.Core 4.158.0 | still-needed | Auto mode no longer pre-initializes: forcing the discrete adapter by LUID without Windows' High performance setting dropped frames after the present on a hybrid laptop. The developer modes still use the workaround.
- 2026-12-03 | SkiaSharp.Views.Maui.Core 4.159.0 | still-needed | No adapter option at v4.159.0; the only managed MAUI view change is SKGLView's Window binding, and GlesContext is unchanged. ANGLE is still chromium/8118 (d39da9a2ab). The probe was not re-run.

## WA-SKIASHARP-0013: SKXamlCanvas takes the display scale only in its Loaded event

- Status: active
- Added: 2026-12-16
- GnollHack version: 3.58 (458)
- Component: SkiaSharp
- Package: SkiaSharp.Views.Maui.Core (SkiaSharp.Views.WinUI)
- Defective version: SkiaSharp.Views.Maui.Core 4.159.0
- Platforms: Windows (MAUI)
- Upstream issue: https://github.com/dotnet/SkiaSharp/issues/6043
- Upstream status when added: unreported
- Upstream status: reported
- Last checked: 2026-12-16
- Code: `win/win32/xpl/GnollHackM/Platforms/Windows/GHSKXamlCanvas.cs` (`GHSKXamlCanvas`); `win/win32/xpl/GnollHackM/Platforms/Windows/WindowsPlainSKCanvasViewHandler.cs` (`WindowsPlainSKCanvasViewHandler`); `win/win32/xpl/GnollHackM/Platforms/Windows/WindowsSKCanvasViewHandler.cs` (`WindowsSKCanvasViewHandler.CreatePlatformView`); `win/win32/xpl/GnollHackX/GnollHackX/CustomLabel.cs` (`AutoSizeSKCanvasViewHandler.CreatePlatformView`); `win/win32/xpl/GnollHackM/MauiProgram.cs` (`MauiProgram.CreateMauiApp`)
- Remove when: SkiaSharp's `SKXamlCanvas` takes `XamlRoot.RasterizationScale` before its first paint, GnollHack adopts that release, and Verify removal passes.
- Related: WA-SKIASHARP-0007

**Symptom.** At a display scale above 100%, a canvas that is created after its page, such as
a row of the Key Bindings page's Actions list, appears for a moment drawn at `1 / scale` of
its size (80% at 125%) in the top-left of its area, then at full size. It stays shrunk for as
long as the UI thread is busy, up to a few hundred milliseconds.

**Cause.** `SKXamlCanvas.Dpi` starts at 1 and is read from `XamlRoot.RasterizationScale`
only in `OnLoaded`. The canvas sizes its bitmap with `Dpi` and scales its brush by `1 / Dpi`.
WinUI raises `Loaded` once per frame tick and lays out three more times after that, so a
canvas first laid out late in a tick paints its queued first frame at `Dpi` 1. At its `Loaded`
in the next tick, `UpdateBrushScale` shows that bitmap at `1 / scale` until the repaint
queued by `OnXamlRootChanged` runs. `XamlRoot` itself is already set when the canvas first
gets a size. The UWP version read the scale in the constructor from `DisplayInformation`,
which WinUI 3 lacks.

**Workaround.** `GHSKXamlCanvas` subclasses `SKXamlCanvas`. At every `SizeChanged`, which
runs in the layout pass before the paint the base class queued, it sets the private `Dpi`
setter from `XamlRoot.RasterizationScale` and calls the private `UpdateBrushScale`, both by
reflection. If its scale still differs from the window's when it paints, it clears the
surface instead and repaints when the scale is synced or at `Loaded`, so nothing is drawn at
a wrong scale even if the reflection targets disappear. That fallback logs one line. All three
Windows canvas handlers create it: `WindowsPlainSKCanvasViewHandler`, registered for plain
`SKCanvasView` in `MauiProgram.CreateMauiApp`, plus `WindowsSKCanvasViewHandler` and
`AutoSizeSKCanvasViewHandler`.

**Verify removal.** Remove `GHSKXamlCanvas`, `WindowsPlainSKCanvasViewHandler` and its
registration, and the two `CreatePlatformView` overrides. Then:
- Build for Windows.
- At 125% display scaling, record the Key Bindings page opening 12 times, the first one right
  after the app starts, with a screen sampler of at least 40 frames a second. No frame may
  show the Actions rows drawn at 80% of their size.

Checks:
- 2026-12-16 | SkiaSharp.Views.Maui.Core 4.159.0 | still-needed | SKXamlCanvas reads XamlRoot.RasterizationScale only in OnLoaded at v4.159.0 and on main ee5392264e; Dpi's private setter and UpdateBrushScale exist in the shipped SkiaSharp.Views.Windows.dll.
- 2026-12-16 | SkiaSharp.Views.Maui.Core 4.159.0 | still-needed | Reported as dotnet/SkiaSharp#6043, with a standalone WinUI 3 repro (40 of 40 late canvases first painted at Dpi 1, 0 of 40 control canvases).
