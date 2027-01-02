# .NET Runtime Workarounds

- Component: .NET runtime (CoreCLR, Mono, GC, BCL, AOT compilers)
- Upstream: https://github.com/dotnet/runtime
- ID prefix: WA-RUNTIME

Entries follow the schema in [README.md](README.md). Append workarounds before the
`<!-- known-issues -->` line if there is one, otherwise at the end of the file, and known
issues at the end of the file. Never renumber or reuse an ID.

<!-- entries -->

## WA-RUNTIME-0001: Mono LLVM AOT breaks System.Net.Sockets on Android

- Status: active
- Added: 2025-05-14 (from git history)
- GnollHack version: 2.38 (256)
- Component: .NET runtime
- Package: Microsoft.NETCore.App.Runtime.AOT.Cross.android-arm64
- Defective version: .NET 9 Mono AOT compiler (SDK 9.0.300)
- Platforms: Android
- Upstream issue: https://github.com/dotnet/runtime/issues/104599
- Upstream status when added: reported
- Upstream status: wontfix
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackM/CompileMonoAoTLibraries2.targets` (`CompileMonoAotLibraries`); `win/win32/xpl/GnollHackM/GnollHackM.csproj` (`Import CompileMonoAoTLibraries2.targets`)
- Remove when: GnollHack's Android build no longer AOT-compiles with Mono and LLVM (for example after moving Android to CoreCLR), or a Mono release compiles System.Net.Sockets.dll correctly with LLVM, and Verify removal passes.

**Symptom.** In an Android build with `EnableLLVM`, networking through
`System.Net.Sockets` fails at run time. The commits that introduced the workaround were
getting the Azure storage client to work with LLVM.

**Cause.** Mono's LLVM AOT compilation of `System.Net.Sockets.dll` produces code that fails
at run time. Upstream closed the issue as not planned, since a workaround exists and the
configuration (Mono with LLVM) is not the default.

**Workaround.** When LLVM is enabled on Android, `CompileMonoAoTLibraries2.targets` runs
after `_AndroidAotCompilation` and AOT-compiles the linked `System.Net.Sockets.dll` for
android-arm64 again with `UseLLVM="false"`, then copies the result over the LLVM output.
This is the "AOT build without LLVM" suggested in the upstream issue.

**Verify removal.** Remove the `Import` of `CompileMonoAoTLibraries2.targets`. Then:
- Build and install an Android Release build with LLVM on an arm64 device.
- Use every network feature, including the Azure blob uploads and downloads and the
  server posts, and confirm each succeeds.

Checks:
- 2026-10-23 | .NET SDK 10.0.402 (runtime 10.0.13), workload android 36.1.118 | still-needed | Issue closed as not planned; no fix exists, and Android on .NET 10 still uses Mono with LLVM.

## WA-RUNTIME-0002: GC.GetTotalMemory walks the whole major heap on Mono

- Status: active
- Added: 2026-10-01 (from git history)
- GnollHack version: 3.21 (421)
- Component: .NET runtime
- Package: Mono runtime
- Defective version: .NET 10 Mono (SDK 10.0.401)
- Platforms: Android, iOS
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackX/GnollHackX/FrameTimeProfiler.cs` (`FrameTimeProfiler.HeapSampleIntervalMs`)
- Remove when: GnollHack's Android and iOS builds no longer run on Mono, or Mono reports the used heap size without iterating every object, and Verify removal passes.

**Symptom.** Reading the managed heap size on the UI thread takes milliseconds per call on
Android and iOS, which shows up as frame time in the profiler that measures it.

**Cause.** On Mono, `GC.GetTotalMemory(false)` reaches SGen's `major_get_used_size`, which
iterates every object in the major heap to sum their sizes.

**Workaround.** While the frame-time profiler is enabled, a timer samples the heap size
once a second on a pool thread. `BeginFrame` reads the sample and calls
`GC.GetTotalMemory` directly only after a collection.

**Verify removal.** Call `GC.GetTotalMemory(false)` in `BeginFrame` on every frame
instead of the sample. Then:
- Build for Android.
- Enable the frame-time profiler during a game, and confirm the UI thread's CPU time per
  frame does not grow compared with the sampled version.

Checks:
- 2026-10-23 | .NET SDK 10.0.402 (runtime 10.0.13), workload android 36.1.118, workload ios 27.0.10722 | still-needed | major_get_used_size still iterates all objects in dotnet/runtime.

## WA-RUNTIME-0003: DllNotFoundException does not carry the Win32 load error

- Status: active
- Added: 2026-10-22 (from git history)
- GnollHack version: 3.29 (429)
- Component: .NET runtime
- Package: CoreCLR
- Defective version: .NET 10 CoreCLR (SDK 10.0.402)
- Platforms: Windows (MAUI)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-10-23
- Code: `win/win32/xpl/GnollHackM/NativeLibraryPreflightWindows.cs` (`NativeLibraryPreflightWindows`)
- Remove when: the runtime exposes the Win32 error of a failed native library load on the exception, GnollHack adopts that release, and Verify removal passes.

**Symptom.** When Windows refuses to load the game library, for example under Smart App
Control, the app cannot tell why: the exception does not say which Win32 error occurred.

**Cause.** CoreCLR's `LoadLibErrorTracker` puts the HRESULT only into the
`DllNotFoundException` message text, not into `HResult`, and for `ERROR_BAD_EXE_FORMAT`
throws a `BadImageFormatException` without it.

**Workaround.** `ProbeLoadError` loads the file again with `LoadLibraryExW` from the
application folder, with the loader's error box suppressed, to recover the Win32 error.
The failure is reported to Sentry with the error and the Smart App Control state, and a
failure of the game library shows a message box explaining the cause.

**Verify removal.** Read the Win32 error from the exception instead of calling
`ProbeLoadError`. Then:
- Build for Windows.
- Rename or corrupt `gnollhackwin.dll` in the output folder, start the game, and confirm
  the reported error code matches the one `ProbeLoadError` gave (126 for a missing file).

Checks:
- 2026-10-23 | .NET SDK 10.0.402 (runtime 10.0.13) | still-needed | LoadLibErrorTracker in dotnet/runtime still passes the HRESULT only as message text.

<!-- known-issues -->

## KI-RUNTIME-0001: Mono lock-free mempool chunk overflow aborts on the Finalizer thread

- Status: open
- Added: 2026-10-23
- GnollHack version: 3.29 (429)
- Component: .NET runtime
- Package: Mono runtime, workload android
- Defective version: .NET 10 Mono (SDK 10.0.402)
- Platforms: Android
- Impact: crash
- Sentry: GNOLLHACK-HJ
- Upstream issue: https://github.com/dotnet/runtime/issues/136356, https://github.com/dotnet/runtime/pull/129843
- Upstream status when added: fixed-unreleased
- Upstream status: fixed-unreleased
- Fixed upstream in: https://github.com/dotnet/runtime/pull/129843 (in .NET 11 from v11.0.0-preview.7; not in release/10.0)
- Last checked: 2026-10-23
- Resolve when: GnollHack's Android build uses a stable .NET runtime containing dotnet/runtime#129843 (11.0, or a 10.0 servicing release if the fix is backported), and Verify fix passes.

**Symptom.** The Android app aborts with SIGABRT and the message `Assertion at
.../mono/metadata/memory-manager.c:85, condition 'chunk->pos + size <=
GINT_TO_UINT(chunk->size)' not met`. The crashed thread is Mono's `Finalizer`, and Sentry
receives only the tombstone, with no managed stack.

**Cause.** `lock_free_mempool_chunk_new` reserves 24 bytes for the chunk header, but the data
starts at offset 32, so a request of a whole number of pages minus 24 bytes overflows a fresh
chunk. The lock-free pool is used only to decode AOT unwind information in async context,
for signal-safe stack walks. On the Finalizer thread that means Mono's SIGQUIT thread dump
or its native crash reporter. What sends the signal is unverified; an ANR or vendor
(MIUI) monitor is the leading guess. iOS runs the same Mono code, but no trigger has been seen
there.

**Why no workaround.** The overflow is inside Mono's native runtime. No runtime option was
found that avoids the async-context unwind path, and the signal that starts the thread dump
comes from the OS or a vendor monitor, not from GnollHack. Fixing it locally would mean
shipping a patched libmonosgen.

**Verify fix.** After GnollHack's Android build moves to a runtime containing the fix, no
`memory-manager.c:85` abort is reported from a release built with it for 90 days. If the
trigger is confirmed as SIGQUIT, also run `adb shell kill -3 <pid>` repeatedly during a game
on an arm64 device, and confirm that logcat shows Mono's thread dump and the app survives.

Checks:
- 2026-10-23 | .NET SDK 10.0.402, workload android 36.1.118 | still-present | dotnet/runtime#129843 merged to main on 2026-06-25; in release/11.0 (tags v11.0.0-preview.7, rc.1, rc.2), not in release/10.0, no backport PR found. No upstream issue exists; the pull request is the only upstream record. One event, Android 15 (Redmi), 3.29+429.
- 2026-10-23 | .NET SDK 10.0.402, workload android 36.1.118 | still-present | Correction: dotnet/runtime#136356, opened 2026-10-23, asks for a release/10.0 backport of #129843 (open, untriaged); the previous line's "no upstream issue exists" was wrong.

## KI-RUNTIME-0002: CoreCLR GC-bridge weak-reference scan stalls JNI entries on Android

- Status: open
- Added: 2026-12-05
- GnollHack version: 3.45 (445)
- Component: .NET runtime
- Package: CoreCLR runtime, workload android
- Defective version: .NET 11.0.0 CoreCLR (SDK 11.0.100)
- Platforms: Android
- Impact: hang
- Sentry: GNOLLHACK-K8, GNOLLHACK-KB, GNOLLHACK-KC, GNOLLHACK-KG, GNOLLHACK-KH, GNOLLHACK-JQ, GNOLLHACK-HX, GNOLLHACK-KZ, GNOLLHACK-M6, GNOLLHACK-M7, GNOLLHACK-M9, GNOLLHACK-MB, GNOLLHACK-MJ, GNOLLHACK-MG, GNOLLHACK-MH
- Upstream issue: https://github.com/dotnet/runtime/issues/139025
- Upstream status when added: unreported
- Upstream status: reported
- Last checked: 2027-01-02
- Resolve when: GnollHack's Android build uses a .NET runtime whose cross-reference processing no longer scans every weak handle once per dead bridge peer, and Verify fix passes.
- Related: GNOLLHACK-JR, GNOLLHACK-K5, dotnet/runtime#131370, dotnet/runtime#131952, dotnet/runtime#137546, GNOLLHACK-KY, GNOLLHACK-JS, GNOLLHACK-M8, GNOLLHACK-MC, GNOLLHACK-MN, GNOLLHACK-K4, WA-MAUI-0041, WA-MAUI-0044

**Symptom.** An Android thread that enters .NET from Java while a GC-bridge round is running waits
in libcoreclr, in an untimed `pthread_cond_wait` directly under the JNI entry (`n_onDraw`,
`n_onDrawFrame`, `n_run`, `n_onOrientationChanged`, `n_onReceive`), until the round finishes. Rounds of tens of seconds produce input or
broadcast ANRs. With the SurfaceView map canvas the waiting thread can be the map's GL thread, and
the UI thread then blocks in `GLSurfaceView$GLThread.onWindowResize` without entering .NET itself
(GNOLLHACK-KB).

**Cause.** After a collection, CoreCLR's cross-reference processing
(`FinishCrossReferenceProcessing` → `Ref_NullBridgeObjectsWeakRefs`) calls
`NullBridgeObjectWeakRef` for every weak handle once per dead bridge peer, so its cost grows with
weak handles × dead peers. In the field dumps the scan thread was the only running thread, with
43,000-47,000 JNI global references, mostly on low-RAM phones with much of the heap in swap, but also on
a phone with 12 GB of RAM and little in swap.

**Why no workaround.** The scan and the wait are inside libcoreclr, and every collection with bridge
objects runs one. GnollHack can avoid starting a collection at a bad moment, and does not start one
on the first map paint after a resume; on Android it starts none on the UI thread when a game
restarts from its save, or when a menu, prompt, text window, command canvas or the game menu closes,
nor on any thread for a memory warning that arrives while the app is in the foreground, but it cannot
stop the runtime's own collections. It can only leave fewer dead peers for the scan. The largest source
found, MAUI's tilt-sensor listener with about 95 % of all peers in real play, is avoided by WA-MAUI-0041.
The next largest, MAUI's window inset listener with one object for each layout at every inset
pass, is avoided by WA-MAUI-0044.
The peers of ordinary UI work remain.

**Verify fix.** After GnollHack's Android build moves to a runtime with a fixed scan, run the
reproduction in https://github.com/dotnet/runtime/issues/139025#issuecomment-7953990244 (200,000
weak references and 20,000 dead peers on a Pixel 6a Release build) and confirm the bridge wait stays
below 100 ms. Then confirm no ANR whose dump shows a thread in `NullBridgeObjectWeakRef` is reported
from a release built with that runtime for 90 days.

Checks:
- 2026-12-05 | .NET 11.0.0 (SDK 11.0.100), workload android 37.2.29 | still-present | Proven by disassembly in GNOLLHACK-K8 (3.45+445, Galaxy A40, Android 11); second field event GNOLLHACK-KB/KC (3.47+447, Galaxy A03s, Android 13, SurfaceView map) with identical libcoreclr pcs. No upstream issue for the quadratic scan; a dotnet/runtime report is drafted in the plans repository, not filed. Related upstream: #131370 (open, CoreCLR frame drops), #137546 (closed, bridge blocks weak-reference reads), PR #131952 (merged to main 2026-09-28, reduces weak-reference blocking; main only).
- 2026-12-09 | .NET 11.0.0 (3.51+451) and .NET 11.0.1 (SDK 11.0.101, workload android 37.2.65) | still-present | Three more field events on a Galaxy A03s (Android 13): GNOLLHACK-KG, GNOLLHACK-KH, and the 2026-12-09 event of GNOLLHACK-JR, each with the UI thread at the bridge wait and the bridge thread in NullBridgeObjectWeakRef. KG's round followed GamePage.RestartGame's forced full collection on the UI thread right after a resume; RestartGame no longer collects on Android. The 11.0.1 libcoreclr has the same loop; dotnet/runtime#131952 is not on release/11.0.
- 2026-12-13 | .NET 11.0.1 (3.55+455), workload android 37.2.65 | still-present | First field event from an 11.0.1 build: GNOLLHACK-JQ with its GNOLLHACK-HX companion (Galaxy A03s, Android 13). Disassembly of the 11.0.1 libcoreclr puts the UI thread at the untimed bridge wait (vaddr 0x44576c) under `n_onOrientationChanged` and the only running thread in the NullBridgeObjectWeakRef loop (vaddr 0x418908, the 11.0.0 loop shifted by 0x578). The freeze happened in ordinary play with no GnollHack-forced collection on record, lasted at least 10 s and recovered; JNI globals 33,553. Analysis: plans repository, 2026-12-13/sentry_jq_hx_regression.
- 2026-12-15 | .NET 11.0.1 (3.55+455), workload android 37.2.65 | still-present | GNOLLHACK-KZ (Galaxy A03s, Android 13): input ANR in ordinary play, UI thread in an untimed wait from runtime-generated code (`/memfd:doublemapper`) under `ChoreographerFrameTicker.n_doFrame`, the only running thread at pc 0x394908 in libcoreclr, which is the JQ loop vaddr 0x418908 under a constant 0x84000 offset (inferred from the waiters, not disassembled). Suspected trigger: the nursery collection GnollHack forced on the UI thread 0.125 s after a menu closed. The same morning GNOLLHACK-KY measured GnollHack's own `CollectGarbageAtStart` at 17,670 ms on the UI thread after a style-0 resume. GnollHack no longer forces either on Android. Analyses: plans repository, 2026-12-15/sentry_gnollhack_kz and sentry_gnollhack_ky.
- 2026-12-20 | .NET 11.0.1 (3.61+461), workload android 37.2.65 | still-present | GNOLLHACK-M6 (Galaxy A31, Android 12, about 6 GB RAM): a 14.9 s UI stall 0.46 s after a resume that restarted the game from its save, reported as a background ANR. The dump, taken inside the stall, has the main thread under `BatteryBroadcastReceiver.n_onReceive` and the map's GL thread under `n_onDrawFrame` at the bridge wait (vaddr 0x44576c), and the only running thread in the NullBridgeObjectWeakRef loop (vaddr 0x4188f4, disassembled); JNI globals 43,781. `RestartGame` forced no collection (the skip breadcrumb is present, the last forced collection was 524 s earlier), so a runtime-started collection hit the scan at the same point in the restart. First event from a phone with more than 4 GB RAM. Analysis: plans repository, 2026-12-20/sentry_gnollhack_m6.
- 2026-12-20 | .NET 11.0.1 (3.59+459), SDK 11.0.101 | still-present | Two input ANRs on one Galaxy A03s (Android 13), seven minutes apart: the second event of GNOLLHACK-KG and a GNOLLHACK-JS event, each with a GNOLLHACK-HX companion that puts the waiters (main thread, the map's GL thread) at pc 0x3c176c and the only running thread at pc 0x394908 in libcoreclr, the KZ offsets. Sentry labels those frames `/system/lib64/libhwui.so` because the library loads from the APK, so its grouping is unreliable for this entry. KG's 16.1 s stall began when GnollHack's memory-pressure collection, requested by the map paint after a Critical memory warning, began; on Android GnollHack no longer collects for a memory warning while the app is in the foreground. JS's 22.6 s stall had no forced collection in the preceding 323 s. Both recovered, and the player closed the app from the ANR dialog. Analysis: plans repository, 2026-12-20/sentry_gnollhack_kg.
- 2026-12-20 | .NET 11.0.1 (3.61+461), workload android 37.2.65 | still-present | GNOLLHACK-M7 with its GNOLLHACK-HX companion (moto g05, Android 15, about 4 GB RAM, 990 MB in swap): input ANR in ordinary play on the Canvas map, main thread under `BatteryBroadcastReceiver.n_onReceive` at the bridge wait (vaddr 0x44576c, disassembled). The dump caught the end of the round: the GC-bridge thread (`GCBridge::bridge_processing`, 34 s of run time) was running at the kernel's waiting-channel snapshot and idle in `sem_wait` 450 ms later, so no thread was in the NullBridgeObjectWeakRef loop and the attribution rests on that timing, not on a caught scan. JNI globals 46,628. The `UI stall` breadcrumb fell out of the trail, so the trigger is unknown. The UI recovered within 25 s, the game was saved, and the player closed the app from the ANR dialog 100 s after the dump. First Motorola and first Android 15 event. Analysis: plans repository, 2026-12-20/sentry_gnollhack_m7.
- 2026-12-22 | .NET 11.0.1 (3.61+461), workload android 37.2.65 | still-present | Upstream: dotnet/runtime#139025, opened 2026-12-10 by a third party, describes this scan. It is open and untriaged; a runtime team member confirmed the quadratic cost on 2026-12-15 and named a second problem, dead peers promoted to generation 2 waiting for the next full collection and dying together. dotnet/runtime#139371 was closed as its duplicate, and no fix pull request was found. The drafted report is not filed as an issue of its own. Field: both events of GNOLLHACK-M9 (Galaxy A03s, Android 13), UI stalls of 17.2 s and 19.5 s in ordinary play, each with a GNOLLHACK-HX companion and a dump taken inside the stall: main thread at the bridge wait (pc 0x3c176c) under `RunnableImplementor.n_run`, the only running app thread in the scan loop (pc 0x394908 and 0x394904, vaddr 0x418908 and 0x418904 by the GNOLLHACK-M6 disassembly); JNI globals 31,257 and 34,829. No GnollHack-forced collection on record started either. GNOLLHACK-M8 (3.59+459, same phone) is probably the same, but its dump was taken after the UI had recovered. Analysis: plans repository, 2026-12-22/sentry_m8_m9_ma_anr.
- 2026-12-22 | .NET 11.0.1 (SDK 11.0.101), workload android 37.2.65 | still-present | GnollHack's field data and a one-file reproduction are posted on dotnet/runtime#139025 (https://github.com/dotnet/runtime/issues/139025#issuecomment-7953990244), with a request to service the fix to .NET 11. The reproduction was run on a Pixel 6a (Android 17, Release build): 200,000 weak references and 20,000 dead peers wait 2,261 ms. The issue is still open and untriaged.
- 2026-12-22 | .NET 11.0.1 (3.63+463), workload android 37.2.65 | still-present | GNOLLHACK-MB with its GNOLLHACK-HX companion (Galaxy XCover 5, Android 14, 4 GB RAM): a 15.9 s UI stall while the game page opened for a second game in the same process. The dump, taken 13.8 s into the stall, has the main thread at pc 0x3c176c under `ScopedFragment.n_onCreateView` and the only running app thread in the scan loop (pc 0x394908). First Android 14 event, and the first from a build that skips the memory-pressure collection in the foreground: the last forced collection was 13 minutes earlier, so the runtime started this one. The scan thread had used 14.08 s of CPU in a process 857 s old, so nearly all of its scanning was this round. `globals=35707` in the dump, like the JNI globals quoted in the lines above, is ART's table height with freed slots included, not a count of live references; .NET's own count right after the stall begins with the digit 8 (the rest was cut off), so most of the references were probably dead peers. Analysis: plans repository, 2026-12-22/sentry_gnollhack_mb.
- 2026-12-24 | .NET 11.0.1 (3.65+465), workload android 37.2.65 | still-present | Measured on a Pixel 6a with a test app: one collection froze the UI for 5.2 s with 30,000 dead peers and for 8.2 s with 40,000 when pinned to the 1.8 GHz cores, while the .NET pause was at most 0.14 s. In GnollHack, 95 % of the peers made in real play came from DeviceDisplay.MainDisplayInfoChanged, about 3,300 left per minute of holding the phone; WA-MAUI-0041 removes them. Its effect on players' phones is unverified. GNOLLHACK-MC (3.61+461, Galaxy A03s) is probably this issue, but its dump was taken after the UI had recovered; the same phone's next ANR, in GNOLLHACK-KZ, has the scan running at pc 0x394904 in a 21.3 s stall. Analyses: plans repository, 2026-12-24/sentry_gnollhack_mc and gc_bridge_object_count.
- 2026-12-27 | .NET 11.0.1 (3.65+465), workload android 37.2.65 | still-present | First proven field events from a build with WA-MAUI-0041: GNOLLHACK-MJ (Galaxy A16 5G, Android 17, a 14.1 s stall) and GNOLLHACK-MG (OPPO A18, Android 14, 5.8 s), each with the main thread at pc 0x3c176c and the only running app thread in the scan loop (pc 0x394908 and 0x3948fc). GNOLLHACK-MH and a second GNOLLHACK-KH event, from 3.61+461 on the Galaxy A03s, show the same pair (pc 0x394904). ART's table height was 46,722 and 46,634 in the two 3.65 dumps, about 600 above the 46,080 references at which .NET for Android forces a full collection for every new reference (`AndroidRuntime.CreateGlobalReference`, tag 37.2.65); whether that started these rounds is unproven. On a Pixel 6a, 63 % of the peers made in three minutes of real play were `WindowInsetsCompat` objects from MAUI's inset listener, 232 of them when a text prompt was first shown on the game page; WA-MAUI-0044 stops the passes at each page's content root. Analyses: plans repository, 2026-12-27/sentry_mj_mg_kh_mh_bridge_scan.
- 2026-12-29 | .NET 11.0.1 (3.66+466), workload android 37.2.65 | still-present | First proven field event from a build with WA-MAUI-0041 and WA-MAUI-0044, and the first on a phone with plenty of memory: a GNOLLHACK-K8 event of 2026-12-28 with its GNOLLHACK-K4 companion (Blackview BV9300, Android 12, 12 GB RAM). A 7.0 s stall, with the dump taken 6.1 s into it: main thread at pc 0x3c176c under `SKCanvasView.n_onDraw`, the bridge thread running in the scan loop (pc 0x3948f4). The last collection GnollHack forced was 41.8 minutes earlier. ART's table height was 46,592, again just above the 46,080 limit. GNOLLHACK-MN (3.61+461, Galaxy A03s) is probably this issue, but its dump was taken after the UI had recovered. The scan runs on the `GCBridge::bridge_processing` thread itself, whose frame is missing from the dump while it scans. Upstream: dotnet/runtime#139025 is assigned, and a team member posted a hash-set prototype on 2026-12-26 that makes the scan linear (https://github.com/simonrozsival/runtime/tree/gcbridge-null-weakrefs-hashset); a contributor measured a similar one at 29 to 41 times faster with 20,000 dead peers. No pull request was found, and main and release/11.0 still have the loop. dotnet/android#13974 (open) limits the forced collections repeated above the 46,080 limit. The 3.65 and 3.66 field data and a request to service the fix to .NET 11 are posted (https://github.com/dotnet/runtime/issues/139025#issuecomment-8179260492). Analysis: plans repository, 2026-12-29/sentry_gnollhack_mn.
- 2027-01-02 | .NET 11.0.1 (3.67+467), workload android 37.2.65 | still-present | First proven field event on 3.67, which has WA-MAUI-0041, WA-MAUI-0044 and both forced-collection skips: a GNOLLHACK-K8 event of 2027-01-01 with its GNOLLHACK-K4 companion (moto g 5G (2022), Android 13, 4 GB RAM). The dump, taken inside the stall, has the main thread at pc 0x3c176c under `SKCanvasView.n_onDraw` and the bridge thread running in the scan loop (pc 0x394908); ART's table height was 46,595. The second GNOLLHACK-KY event, 14 hours earlier on the same phone, is probably this issue: a 6.1 s stall with no collection forced by GnollHack for at least 399 s, but its dump was taken 0.8 s after the UI had recovered. After both stalls Android's "isn't responding" dialog appears to have returned about 5 s after every dismissal although the app worked, inferred from the page size changes in the breadcrumbs, until the process was closed. Upstream: dotnet/runtime#140045, opened 2026-12-30, makes the scan linear with a hash set; it is open, and the runtime team member assigned to #139025 wrote that it needs a .NET 11 backport (https://github.com/dotnet/runtime/pull/140045#issuecomment-8214556357). release/11.0 still has the loop. Analysis: plans repository, 2026-12-15/sentry_gnollhack_ky, report B.

## KI-RUNTIME-0003: CoreCLR segfaults at startup when the OS refuses executable memory

- Status: open
- Added: 2026-12-26
- GnollHack version: 3.65 (465)
- Component: .NET runtime
- Package: CoreCLR runtime, workload android
- Defective version: .NET 11.0.1 CoreCLR (SDK 11.0.101)
- Platforms: Android
- Impact: crash
- Sentry: GNOLLHACK-ME
- Upstream issue: https://github.com/dotnet/runtime/pull/136198, https://github.com/dotnet/runtime/pull/136212
- Upstream status when added: fixed-unreleased
- Upstream status: fixed-unreleased
- Fixed upstream in: https://github.com/dotnet/runtime/pull/136198 (on main only; not in release/11.0)
- Last checked: 2026-12-26
- Resolve when: GnollHack's Android build uses a stable .NET runtime containing dotnet/runtime#136198, and Verify fix passes.

**Symptom.** On a device whose OS refuses to make memory executable for the app, GnollHack closes
at startup with SIGSEGV `SEGV_ACCERR` on the main thread, in `updateVariable<T>` under
`WriteBarrierManager::UpdateEphemeralBounds` in libcoreclr, before any managed code runs. Sentry
receives only the tombstone, sent by a later launch, with no breadcrumbs and no extras. Seen on
GrapheneOS, where the `os.build` tag is a ten-digit release number.

**Cause.** `InitThreadManager` (`src/coreclr/vm/threads.cpp`) discards the result of
`ExecutableAllocator::Commit` for the GC write barrier copy. When the kernel refuses
`mprotect(PROT_READ | PROT_EXEC)` on the runtime's memfd mapping, the page stays `PROT_NONE`, the
barrier is still copied through the separate writable mapping, and the first read of the copy
faults. Reproduced on .NET 11.0.1 for linux-x64 by refusing executable `mprotect` calls. On the
device, the refusal is attributed to GrapheneOS's per-app restriction on dynamic code loading from
memory, whose kernel can deny `execute` on an app's memfd for one process. The event does not
record that setting, so this part is unverified.

**Why no workaround.** CoreCLR needs executable memory for the JIT and for its own stubs, so no
GnollHack setting lets it start where the OS refuses that memory. Two runtime switches were tried
in the reproduction and change only how startup fails: `DOTNET_EnableWriteXorExecute=0` moves the
fault to the copy in `InitThreadManager`, and `DOTNET_UseGCWriteBarrierCopy=0` ends in
`Failed to create CoreCLR, HRESULT: 0x8007000E`. A check in Java before the runtime loads, to show
a message, was considered and not tried: GrapheneOS already notifies the user which app was
blocked. The upstream fix turns the segmentation fault into a reported startup failure. It does not
let the app start.

**Verify fix.** After GnollHack's Android build moves to a runtime containing dotnet/runtime#136198,
run the reproduction from the analysis report on that runtime: a self-contained hello-world for
linux-x64 with the report's `deny_exec.c` shim preloaded, in a WSL 2 distribution. Confirm that it
ends with a reported startup failure and no SIGSEGV. Then confirm that no event in GNOLLHACK-ME
comes from a release built with that runtime for 90 days.

**Player guidance.** On GrapheneOS, GnollHack needs dynamic code loading from memory to be allowed
in the app's exploit protection settings. The setting's exact label was not checked on a device.

Checks:
- 2026-12-26 | .NET 11.0.1 (3.65+465), workload android 37.2.65 | still-present | One event, GNOLLHACK-ME (Pixel 10a, GrapheneOS 2026121601, Android 17). The mechanism was read in dotnet/runtime at v11.0.1 and reproduced on 11.0.1 for linux-x64. dotnet/runtime#136198 (checks the commit) and #136212 (probes the mapping at startup and turns W^X off) were merged to main on 2026-10-23; no release tag contains them, release/11.0 still has the unchecked call, and no backport pull request was found. A stock Android 17 Pixel 6a on the same Android release runs 3.65+465. Analysis: plans repository, 2026-12-26/sentry_me_write_barrier_segv.
