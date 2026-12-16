# Sentry Workarounds

- Component: Sentry SDKs (sentry-dotnet, Sentry.Maui, sentry-java, sentry-native, sentry-cocoa)
- Upstream: https://github.com/getsentry/sentry-dotnet, https://github.com/getsentry/sentry-java, https://github.com/getsentry/sentry-native
- ID prefix: WA-SENTRY

Entries follow the schema in [README.md](README.md). Append workarounds before the
`<!-- known-issues -->` line if there is one, otherwise at the end of the file, and known
issues at the end of the file. Never renumber or reuse an ID.

<!-- entries -->

## WA-SENTRY-0001: inproc's unhandled-exception filter does not chain to the filter it displaced

- Status: active
- Added: 2026-10-23 (from git history)
- GnollHack version: 3.30 (430)
- Component: sentry-native
- Package: sentry-native
- Defective version: sentry-native 0.17.2
- Platforms: Windows (MAUI)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-11-27
- Code: `win/win32/xpl/gnhsentrywin/gnhsentry.c` (`gnh_unhandled_filter`); `win/win32/xpl/gnhsentrywin/gnhsentry.c` (`gnh_crash_install`); `win/win32/xpl/GnollHackM/GHSentryNative.cs` (`GHSentryNative.InitOnce`)
- Remove when: GnollHack uses a sentry-native release whose inproc backend calls the previous unhandled-exception filter, and Verify removal passes.
- Related: WA-SENTRY-0002

**Symptom.** Once sentry-native's inproc backend is initialized, an unhandled managed
exception no longer reaches CoreCLR's unhandled-exception filter, so
`AppDomain.UnhandledException` is not raised and the "Unhandled exception." message and the
".NET Runtime" event-log entry are missing.

**Cause.** `sentry_init` installs inproc's filter with `SetUnhandledExceptionFilter`, and
that filter never calls the filter it displaced.

**Workaround.** `gnh_crash_prepare` records the filter current before `sentry_init`.
`gnh_crash_install` puts `gnh_unhandled_filter` in front of sentry-native's filter; it hands
every exception except a CLR exception to sentry-native and then passes every exception to
the recorded filter. `gnh_crash_uninstall` gives the slot back before `sentry_close`. When
the install fails, `GHSentryNative.InitOnce` closes sentry-native and runs without native
crash capture. Fail-fast exceptions (`__fastfail`, `STATUS_STACK_BUFFER_OVERRUN`,
`RaiseFailFastException`, CoreCLR's own fail-fast, WinUI's stowed exception, and heap
corruption, `STATUS_HEAP_CORRUPTION`) reach neither the filter nor the vectored handler, so
they are not captured.

**Verify removal.** With a sentry-native release that chains, make `gnh_crash_install`
skip the filter swap and keep only the vectored handler. Then:
- Build gnhsentry.dll and a Windows Release build.
- Raise an unhandled managed exception on the main thread, and confirm that
  `AppDomain.UnhandledException` runs, Sentry .NET reports the exception, and the Windows
  event log has the ".NET Runtime" entry.
- In wizard mode, run `#crashtest` with a segmentation fault, and confirm that exactly one
  native crash report is uploaded at the next start.

Checks:
- 2026-10-23 | sentry-native 0.17.2 | still-needed | No upstream issue found; the pinned release does not chain.
- 2026-11-16 | sentry-native 0.17.6 | still-needed | inproc's handle_exception returns EXCEPTION_CONTINUE_SEARCH without calling g_previous_handler, which only shutdown restores; no upstream issue found.
- 2026-11-27 | sentry-native 0.17.7 | still-needed | src/backends/sentry_backend_inproc.c is unchanged from 0.17.6, so handle_exception still returns without calling g_previous_handler; no upstream issue found.

## WA-SENTRY-0002: Native faults under managed frames never reach inproc's crash handler

- Status: active
- Added: 2026-10-23 (from git history)
- GnollHack version: 3.30 (430)
- Component: sentry-native
- Package: sentry-native
- Defective version: sentry-native 0.17.2
- Platforms: Windows (MAUI)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-11-27
- Code: `win/win32/xpl/gnhsentrywin/gnhsentry.c` (`gnh_vectored_handler`)
- Remove when: sentry-native captures hardware faults in native modules called from managed code in a CoreCLR process without help, and Verify removal passes.
- Related: WA-SENTRY-0001

**Symptom.** An access violation or illegal instruction in a native library called from
managed code, such as gnollhackwin.dll, SkiaSharp, FMOD or ANGLE, ends the process
without a sentry-native crash report.

**Cause.** Under managed frames such a fault ends in CoreCLR's fail-fast and never reaches
the unhandled-exception filter, which is the only hook inproc's backend installs on
Windows. Whether the missing capability belongs to sentry-native (a vectored-handler mode)
or to the .NET runtime is not established.

**Workaround.** `gnh_vectored_handler`, a first vectored exception handler installed by
`gnh_crash_install`, passes crash codes raised inside an allowlisted native module to
`sentry_handle_exception`, and then lets the exception continue unchanged, so CoreCLR's
fail-fast and WER still run. It sees first-chance exceptions, so a fault that a listed
module handles itself with `__try`/`__except` would still be captured as a crash. As of
2026-10-24 none of the listed third-party modules shows SEH use beyond its static CRT: the
x64 unwind data names a C scope table with `__except` in 17 to 19 functions per module
(libSkiaSharp 18, libEGL 18, libGLESv2 19, SkiaSharp.Views.WinUI.Native 17, fmod 17,
fmodstudio 9), against 18 in gnollhackwin.dll, whose own code has no `__try`.

**Verify removal.** Disable the `AddVectoredExceptionHandler` call in `gnh_crash_install`.
Then:
- Build gnhsentry.dll and a Windows Release build.
- In wizard mode, run `#crashtest` with a segmentation fault from a game started from the
  main menu.
- Confirm that a native crash report with the faulting gnollhackwin.dll frame is uploaded
  at the next start.

Checks:
- 2026-10-23 | sentry-native 0.17.2 | still-needed | No upstream issue found; inproc installs only the unhandled-exception filter.
- 2026-11-16 | sentry-native 0.17.6 | still-needed | On Windows inproc still installs only SetUnhandledExceptionFilter, no vectored handler; no upstream issue found.
- 2026-11-27 | sentry-native 0.17.7 | still-needed | sentry_backend_inproc.c is unchanged from 0.17.6: on Windows it still installs only SetUnhandledExceptionFilter, no vectored handler; no upstream issue found.

## WA-SENTRY-0003: Sentry .NET captures no native crashes in JIT desktop builds

- Status: active
- Added: 2026-10-22 (from git history)
- GnollHack version: 3.29 (429)
- Component: sentry-dotnet
- Package: Sentry, Sentry.Maui
- Defective version: Sentry 6.12.1
- Platforms: Windows, Linux, macOS
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-11-27
- Code: `win/win32/xpl/GnollHackM/GHSentryNative.cs` (`GHSentryNative`); `win/win32/xpl/GnollHackM/GHSentryNativeScopeObserver.cs` (`GHSentryNativeScopeObserver`); `win/win32/xpl/GnollHackM/GnollHackM.csproj` (`SentryNative`); `win/win32/xpl/GnollHackM/Platforms/Avalonia/GHAvaloniaSentry.cs` (`GHAvaloniaSentry.Init`)
- Remove when: Sentry .NET starts its native SDK, with scope sync and crash upload, in JIT builds on Windows, Linux and macOS, GnollHack uses that release, and Verify removal passes.
- Related: WA-SENTRY-0004, WA-SENTRY-0013

**Symptom.** A crash in native code, such as the C game core, is not reported by Sentry .NET
on the Windows, Linux and macOS builds.

**Cause.** Sentry .NET starts its own native SDK only in trimmed or Native AOT builds.
GnollHack ships JIT builds on these platforms.

**Workaround.** `GHSentryNative` initializes sentry-native itself before `SentrySdk.Init`:
gnhsentry.dll on Windows, libsentry.so on Linux, libgnhsentry.dylib on macOS, inproc
backend, with a transport that stores crash envelopes in an outbox that is uploaded at the
next start. It feeds `CrashedLastRun` to Sentry .NET through `GHSentryOptionsInternals`
(WA-SENTRY-0013), and `GHSentryNativeScopeObserver` mirrors the managed scope into the
native one. `SentryNative` is `false` for these builds, so Sentry .NET never starts a
second sentry-native beside it.

**Verify removal.** With a Sentry .NET release that supports native crashes in JIT builds:
- Remove `GHSentryNative.Init` and the scope observer from `WindowsSentryNative` and
  `GHAvaloniaSentry`, and enable the SDK's own native support (remove `SentryNative=false`
  from `GnollHackM.csproj`).
- Build Windows, Linux and macOS Release builds of the game, but with a Debug engine:
  `#crashtest` exists only in Debug engines on every platform.
- In wizard mode, run `#crashtest` with a segmentation fault on each, and confirm that the
  next start uploads a native crash event carrying the managed scope's tags, extras and
  breadcrumbs, and that the release-health session ends as crashed.

Checks:
- 2026-10-23 | Sentry 6.12.1, Sentry.Maui 6.12.1 | still-needed | No upstream issue found; the comment states the SDK's native support is limited to trimmed or Native AOT builds.
- 2026-11-05 | Sentry 6.12.1 | still-needed | macOS: the osx static library is linked only by Native AOT (Sentry.Native.targets); libgnhsentry.dylib added.
- 2026-11-06 | Sentry 6.12.1 | still-needed | Windows (Avalonia): the flavor uses the same sentry-native path as WinUI 3, gnhsentry.dll through GHSentryNative with SentryNative=false.
- 2026-11-16 | Sentry 7.0.0, Sentry.Maui 7.0.0 | still-needed | SentrySdk.Init calls InitNativeSdk only when SentryNative.IsAvailable; Sentry.Native.targets links sentry-native only as static NativeLibrary items and honors SentryNative=false.
- 2026-11-27 | Sentry 7.1.0, Sentry.Maui 7.1.0 | still-needed | SentrySdk.Init and SentryNative are unchanged from 7.0.1; Sentry.Native.targets still links sentry-native only into Native AOT apps, now with sentry-preload.o; getsentry/sentry-dotnet#4867 (opt-in crashpad) is open.

## WA-SENTRY-0004: SentrySdk.CaptureEnvelope can drop native-only event fields

- Status: active
- Added: 2026-10-22 (from git history)
- GnollHack version: 3.29 (429)
- Component: sentry-dotnet
- Package: Sentry, Sentry.Maui
- Defective version: Sentry 6.12.1
- Platforms: Windows (MAUI), Linux, macOS
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-11-27
- Code: `win/win32/xpl/GnollHackM/GHSentryNative.cs` (`GHSentryNative.UploadOutboxAsync`)
- Remove when: Sentry .NET forwards an envelope's bytes unchanged, or WA-SENTRY-0003 is removed, and Verify removal passes.
- Related: WA-SENTRY-0003

**Symptom.** A sentry-native crash envelope sent through `SentrySdk.CaptureEnvelope` can
lose native-only fields, such as registers, signal metadata and `debug_meta` details.

**Cause.** `CaptureEnvelope` re-parses the event into Sentry .NET's model, which does not
keep every field sentry-native writes.

**Workaround.** `UploadOutboxAsync` posts the stored envelope bytes unchanged to the DSN's
envelope endpoint with its own `HttpClient`, oldest first, deleting files that are
accepted or rejected with a 4xx other than 429, and keeping the rest for the next start.

**Verify removal.** Replace the HTTP post with `SentrySdk.CaptureEnvelope`. Then:
- Build a Windows Release build.
- In wizard mode, run `#crashtest` with a segmentation fault, and restart.
- Compare the uploaded event with one sent by the current code: registers, the exception
  mechanism and signal metadata, and the module list must all be present.

Checks:
- 2026-10-23 | Sentry 6.12.1, Sentry.Maui 6.12.1 | unverified | No upstream issue found; not re-tested.
- 2026-11-16 | Sentry 7.0.0, Sentry.Maui 7.0.0 | unverified | EnvelopeItem at 7.0.0 still parses event items with SentryEvent.FromJson; no upstream issue found; not re-tested.
- 2026-11-27 | Sentry 7.1.0, Sentry.Maui 7.1.0 | unverified | EnvelopeItem is unchanged from 7.0.1; no upstream issue found; not re-tested.

## WA-SENTRY-0005: inproc's SA_ONSTACK handlers overflow the alternate stack for CoreCLR's chained handlers

- Status: active
- Added: 2026-10-22 (from git history)
- GnollHack version: 3.29 (429)
- Component: sentry-native
- Package: sentry-native
- Defective version: sentry-native 0.17.2
- Platforms: Linux
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-11-27
- Code: `win/win32/xpl/GnollHackM/Platforms/Linux/GHAvaloniaSentryNative.cs` (`GHAvaloniaSentryNative.ClearAlternateStackOnManagedFaultSignals`)
- Remove when: GnollHack uses a sentry-native release whose CHAIN_AT_START strategy runs the chained handler on the interrupted thread's stack for these signals, and Verify removal passes.

**Symptom.** With sentry-native initialized, a caught `DivideByZeroException` ends the
process.

**Cause.** inproc installs its signal handlers with `SA_ONSTACK`, so CoreCLR's handler,
chained first under `SENTRY_HANDLER_STRATEGY_CHAIN_AT_START`, runs on the small alternate
signal stack. CoreCLR dispatches managed exceptions from its SIGILL, SIGTRAP, SIGBUS and
SIGFPE handlers on the current stack, which then overflows; only its SIGSEGV handler
leaves the alternate stack first.

**Workaround.** After `sentry_init`, `ClearAlternateStackOnManagedFaultSignals` clears
`SA_ONSTACK` from the installed handlers for SIGILL, SIGTRAP, SIGBUS and SIGFPE. SIGSEGV
keeps it for native stack overflows. If the adjustment throws, `GHSentryNative.InitOnce`
closes sentry-native again.

**Verify removal.** Remove the call from `GHAvaloniaSentryNative.AfterInit`. Then:
- Build the Linux Avalonia Release build.
- Run code that throws and catches a `DivideByZeroException` from an integer division,
  and confirm that the game continues.
- In wizard mode, run `#crashtest` with a segmentation fault, and confirm that a native
  crash report is uploaded at the next start.

Checks:
- 2026-10-23 | sentry-native 0.17.2 | still-needed | No upstream issue found; the pinned release still sets SA_ONSTACK.
- 2026-11-16 | sentry-native 0.17.6 | still-needed | install_signal_handlers still sets SA_ONSTACK, and CHAIN_AT_START calls the previous handler from inproc's handler on the alternate stack; no upstream issue found.
- 2026-11-27 | sentry-native 0.17.7 | still-needed | sentry_backend_inproc.c is unchanged from 0.17.6, so install_signal_handlers still sets SA_ONSTACK; no upstream issue found.

## WA-SENTRY-0006: UploadDebugInfoToSentry uploads ELF symbols only for Android

- Status: active
- Added: 2026-10-22 (from git history)
- GnollHack version: 3.29 (429)
- Component: sentry-dotnet
- Package: Sentry
- Defective version: Sentry 6.12.1
- Platforms: Linux
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-11-27
- Code: `win/win32/xpl/GnollHackM/GnollHackM.csproj` (`UploadGnollHackLinuxSoToSentry`)
- Remove when: Sentry's MSBuild integration uploads ELF debug files for Linux JIT builds, GnollHack uses that release, and Verify removal passes.

**Symptom.** A Linux Release build with `SentryUploadSymbols` uploads no native symbols, so
native frames in libgnollhacklinux.so stay unsymbolicated.

**Cause.** In a standard managed build, `Sentry.targets` adds the `elf` symbol type only
when the target platform is Android.

**Workaround.** `UploadGnollHackLinuxSoToSentry` runs after `UploadDebugInfoToSentry` and
uploads the repository copy of libgnollhacklinux.so, which keeps its DWARF, with
`sentry-cli debug-files upload -t elf`. libsentry.so ships stripped with
`--strip-unneeded`, which keeps its exported names, and its debug companion is not kept or
uploaded, because no Linux native event has had a frame in it.

**Verify removal.** Delete the target. Then:
- Build the Linux Avalonia Release build with `SENTRY_AUTH_TOKEN` set and
  `GnhSentryUpload=true`.
- Confirm in the build log that `UploadDebugInfoToSentry` uploads libgnollhacklinux.so,
  and in Sentry that its debug file is present for the build.

Checks:
- 2026-10-23 | Sentry 6.12.1 | still-needed | No upstream issue found; Sentry.targets at 6.12.1 still limits elf to Android.
- 2026-11-16 | Sentry 7.0.0 | still-needed | Sentry.targets:210 at 7.0.0 still adds elf to a standard managed build only for android; no upstream issue found.
- 2026-11-27 | Sentry 7.1.0 | still-needed | Sentry.targets at 7.1.0 changes only the Android ProGuard item and the Native AOT conditions; elf is still added to a standard managed build only for android; no upstream issue found.

## WA-SENTRY-0007: Sentry.Maui invokes the UseSentry options callback twice

- Status: active
- Added: 2026-10-23 (from git history)
- GnollHack version: 3.30 (430)
- Component: Sentry.Maui
- Package: Sentry.Maui
- Defective version: Sentry.Maui 6.12.1
- Platforms: Windows (MAUI)
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-11-27
- Code: `win/win32/xpl/GnollHackM/MauiProgram.cs` (`MauiProgram.CreateMauiApp`)
- Remove when: Sentry.Maui invokes the options callback once, GnollHack uses that release, and Verify removal passes.

**Symptom.** Code with side effects in the `UseSentry` options callback runs twice, so a
one-time initialization placed there, such as sentry-native's, would run twice.

**Cause.** `UseSentry` registers the callback with `services.Configure` and also invokes
it directly on a temporary `SentryMauiOptions` to collect integration event binders.

**Workaround.** `WindowsSentryNative.Init` runs once in `CreateMauiApp`, before the
builder, and the Windows `UseSentry` callback only reads its results.

**Verify removal.** With a fixed Sentry.Maui, move `WindowsSentryNative.Init` into the
Windows `UseSentry` callback. Then:
- Build a Windows Debug build.
- Confirm with a breakpoint or log line that the callback runs once per start, and that
  the native crash capture initializes once.

Checks:
- 2026-10-23 | Sentry.Maui 6.12.1 | still-needed | No upstream issue found; SentryMauiAppBuilderExtensions.UseSentry at 6.12.1 still invokes the callback twice.
- 2026-11-16 | Sentry.Maui 7.0.0 | still-needed | UseSentry at 7.0.0 still registers the callback with services.Configure and invokes it on a temporary SentryMauiOptions; no upstream issue found.
- 2026-11-27 | Sentry.Maui 7.1.0 | still-needed | The only Sentry.Maui source change in 7.1.0 is MauiDeviceData.cs; UseSentry is unchanged; no upstream issue found.

## WA-SENTRY-0008: The Android and iOS scope observers ignore a null extra

- Status: active
- Added: 2026-09-04 (from git history)
- GnollHack version: 3.15 (415)
- Component: Sentry.Maui
- Package: Sentry.Maui
- Defective version: Sentry.Maui 6.9.0
- Platforms: Android, iOS
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-11-27
- Code: `win/win32/xpl/GnollHackX/GnollHackX/GHApp.Sentry.cs` (`GHApp.ClearSentryCrashContextScope`)
- Remove when: The Android and Cocoa scope observers remove the native extra when the value is null, GnollHack uses that release, and Verify removal passes.

**Symptom.** Setting a scope extra to null leaves the previous value in the native SDK's
scope, so a later native crash carries a stale crash-context snapshot.

**Cause.** `AndroidScopeObserver.SetExtra` and `CocoaScopeObserver.SetExtra` log and return
early when the value is null, without removing the native extra.

**Workaround.** `ClearSentryCrashContextScope` never sets null; it overwrites the debug
buffers, game state and crash-context stamp extras with a sentinel string.

**Verify removal.** Change `ClearSentryCrashContextScope` to set the three extras to null.
Then:
- Build an Android Debug build.
- Start a game so that a crash-context snapshot is written, and return to the main menu.
- Crash the process natively from the main menu, for example with
  `adb shell run-as <package> kill -SEGV <pid>`, and restart.
- Confirm that the native crash event carries no "Debug Buffers" or game state extra from
  the finished game. Repeat on iOS with a debugger-induced native crash.

Checks:
- 2026-10-23 | Sentry.Maui 6.12.1 | still-needed | No upstream issue found; both observers at 6.12.1 still return early on null.
- 2026-11-16 | Sentry.Maui 7.0.0 | still-needed | AndroidScopeObserver.SetExtra and CocoaScopeObserver.SetExtra at 7.0.0 still return early on null; no upstream issue found.
- 2026-11-27 | Sentry.Maui 7.1.0 | still-needed | AndroidScopeObserver and CocoaScopeObserver are unchanged from 7.0.1; no upstream issue found.

## WA-SENTRY-0009: A failing exception processor sends the event without its exception

- Status: active
- Added: 2026-10-25
- GnollHack version: 3.31 (431)
- Component: sentry-dotnet
- Package: Sentry
- Defective version: Sentry 6.12.1
- Platforms: all
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-11-27
- Code: `win/win32/xpl/GnollHackM/GHSentryEventFallback.cs` (`GHSentryEventFallback.Apply`)
- Remove when: The SDK keeps a minimal exception on the event when an exception processor fails, GnollHack uses that release, and Verify removal passes.
- Related: GNOLLHACK-HW

**Symptom.** An exception event arrives as `<unlabeled event>`: it has contexts, tags,
extras and breadcrumbs, but no exception, message or stack trace.

**Cause.** `SentryClient.DoSendEvent` catches an exception thrown by an exception processor
that is an `ISdkProcessor`, logs it and continues. `MainExceptionProcessor`, which fills
`SentryEvent.SentryExceptions`, is one, so when it throws, the event is sent without any
exception data. It reads `Exception.Message` first, so an exception whose `Message`
getter throws is enough; an allocation failure when the system commit is exhausted is the
likely cause in GNOLLHACK-HW.

**Workaround.** `GHSentryEventFallback.Apply`, called from every `BeforeSend`, builds a
minimal exception from the exception's type, `HResult` and message, marks it with the
mechanism type `gnollhack.before_send_fallback` and the `Exception Fallback` extra, and
adds the stack trace as an extra when it can be read. An event with neither an exception
nor a message gets a message.

**Verify removal.** Remove the `GHSentryEventFallback.Apply` calls. Then:
- Build a Debug build.
- Capture an instance of a scratch exception class whose `Message` getter throws, with
  `SentrySdk.CaptureException`.
- Confirm in Sentry, or in `BeforeSend` under the debugger, whether the event still has
  `SentryExceptions`. A user-registered exception processor that throws is not a test of
  this, because the SDK drops the whole event for one that is not an `ISdkProcessor`, and
  neither is an exception whose `StackTrace` getter throws, which the processor survives.

Checks:
- 2026-10-25 | Sentry 6.12.1 | still-needed | Reproduced in a scratch console project: a throwing Message getter leaves SentryExceptions empty in BeforeSend; no upstream issue found.
- 2026-11-16 | Sentry 7.0.0 | still-needed | SentryClient.DoSendEvent at 7.0.0 still continues after an ISdkProcessor throws, and MainExceptionProcessor is unchanged from 6.12.1; not re-run.
- 2026-11-27 | Sentry 7.1.0 | still-needed | MainExceptionProcessor is unchanged, and SentryClient.DoSendEvent only adds replay capture after processing; #5943 drops a native Cocoa event when managed processing fails, which does not cover this case; not re-run.

## WA-SENTRY-0010: Sentry's Android ANR events omit the ApplicationExitInfo description

- Status: active
- Added: 2026-10-25
- GnollHack version: 3.31 (431)
- Component: sentry-java
- Package: Sentry
- Defective version: Sentry 6.12.1 (sentry-android 8.60.0)
- Platforms: Android
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-11-27
- Code: `win/win32/xpl/GnollHackM/Platforms/Android/AndroidExitInfoReporter.cs` (`AndroidExitInfoReporter`); `win/win32/xpl/GnollHackM/Platforms/Android/MainActivity.cs` (`MainActivity.OnCreate`); `win/win32/xpl/GnollHackM/Platforms/Android/AndroidManifest.xml` (`io.sentry.anr.attach-thread-dumps`)
- Remove when: Sentry's Android ANR events carry the exit description or the trace header, GnollHack uses that release, and Verify removal passes.
- Related: GNOLLHACK-DQ, GNOLLHACK-DR, GNOLLHACK-JQ, GNOLLHACK-JR, WA-SENTRY-0008

**Symptom.** An Android ANR event in Sentry says only "ANR" or "Background ANR". When the
main thread is idle at the dump, nothing in the event tells an input timeout from a missing
focused window, a service timeout or a broadcast timeout, or says when the dump was taken.

**Cause.** sentry-android's ANR integration reads the exit reason, importance, timestamp and
trace stream from `ApplicationExitInfo` but never `getDescription()`, and it parses the
trace into threads without keeping its `Subject:` header. That parser also files a native
frame in an anonymous mapping, where managed code runs, under the preceding frame's APK path,
and leaves out threads not attached to Java. Its `attachAnrThreadDump` option
attaches the raw dump. Sentry .NET does not expose it in `NativeOptions`, but sentry-android
reads it from the manifest key `io.sentry.anr.attach-thread-dumps`:
`SentryAndroid` applies the manifest meta-data before Sentry .NET's options callback, and
that callback never sets the option.

**Workaround.** `AndroidExitInfoReporter`, started from `MainActivity.OnCreate`, reads the
ANR exits Android recorded since the last report and sends each as a warning message
`Android ANR exit info: <type>`, with the description, the trace `Subject:` and dump-time
lines, and the exit time in the `anr.exit_time` tag and the `ANR Exit Time` extra. From the
`gs1` state summary of WA-SENTRY-0012 it also carries `anr.startup`, the startup milestone the
process had reached (`done` after the main menu), `anr.gc_longest`, the bucket of the longest
garbage collection of the last 10 minutes, and the `ANR Snapshot` text. It parses the
trace's thread dump (`GHAnrTraceSummary`) into the `anr.main_native` tag, the main thread's
wait signature, and `anr.same_wait`, the bucket of other threads in the same wait, and into
the `ANR Main Native Frames`, `ANR APK Threads` and `ANR Thread Count` extras, which keep each
native frame's pc, library, APK offset and BuildId. The report also carries the process's age at
the dump, from the dump's ART metrics block, in the `anr.process_age` tag and the
`ANR Process Age At Dump` extra, and the time from the dump to the exit in `ANR Dump To Exit`. The
message is sent under the release of the build that died and carries `anr.build`, `anr.reporter`
and `anr.report_delay`, as in WA-SENTRY-0012. The `anr.ended_by` tag says whether the player
closed the app from the ANR dialog (`user-closed`) or Android killed it in the background
(`background`). The manifest key
`io.sentry.anr.attach-thread-dumps` in `AndroidManifest.xml` makes Sentry's own ANR event
carry the raw dump as `thread-dump.txt`.

**Verify removal.** With a Sentry release whose ANR events are expected to carry the
description:
- Build an Android Debug build without the tagged sites.
- Cause an ANR as in this entry's first check: `adb shell run-as <package> kill -STOP <pid>`,
  tap the screen until the ANR dialog appears, choose to close the app, and relaunch it.
- Confirm that Sentry's ANR event shows the exit description or the trace `Subject:` line.
- Confirm that Sentry's ANR event, without the manifest key, shows each APK frame's library
  and offset.

Checks:
- 2026-10-25 | Sentry 6.12.1 (sentry-android 8.60.0) | still-needed | No ANR or exit-info class in sentry-android-core 8.60.0 references getDescription; Sentry 6.12.1 NativeOptions has no AttachAnrThreadDump; no upstream issue found.
- 2026-11-16 | Sentry 7.0.0 (sentry-android 8.63.0) | still-needed | AnrV2Integration, ApplicationExitInfoEventProcessor and the thread-dump parsers at 8.63.0 never call getDescription or keep Subject:; Sentry 7.0.0 NativeOptions has no AttachAnrThreadDump; no upstream issue found.
- 2026-11-23 | Sentry 7.0.1 (sentry-android 8.64.0) | unverified | AnrV2Integration still never calls getDescription; attachAnrThreadDump is set through the manifest key io.sentry.anr.attach-thread-dumps, device confirmation pending (task 2026-11-23/sentry_jr_background_anr, M1); no upstream issue found.
- 2026-11-24 | Sentry 7.0.1 (sentry-android 8.64.0) | still-needed | Device runs M1 and M2 on 2026-11-23 (Pixel 6a, Android 17, Release 3.44+444): Sentry's ANR events carried thread-dump.txt and still no description; GnollHack's exit-info events carried the native frames; Sentry's parsed stack gives a frame in an anonymous mapping the preceding frame's APK path and leaves out threads not attached to Java; no upstream issue found.
- 2026-11-27 | Sentry 7.1.0 (sentry-android 8.65.1) | still-needed | AnrV2Integration, ApplicationExitInfoEventProcessor and ApplicationExitInfoHistoryDispatcher were refactored in 8.65.x (AnrCulpritEventHelper) but still never call getDescription; not re-tested on a device.

## WA-SENTRY-0011: UploadDebugInfoToSentry uploads dSYMs only for iOS and Mac Catalyst

- Status: active
- Added: 2026-11-05
- GnollHack version: 3.37 (437)
- Component: sentry-dotnet
- Package: Sentry
- Defective version: Sentry 6.12.1
- Platforms: macOS
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-11-27
- Code: `win/win32/xpl/GnollHackM/GnollHackM.csproj` (`UploadGnollHackMacDsymToSentry`)
- Remove when: Sentry's MSBuild integration uploads dSYMs for osx JIT builds, GnollHack uses that release, and Verify removal passes.
- Related: WA-SENTRY-0006

**Symptom.** A macOS Avalonia Release publish with `SentryUploadSymbols` uploads no native
debug files, so native frames in libgnollhackmac.dylib and libgnhsentry.dylib stay
unsymbolicated.

**Cause.** In a standard managed build, `Sentry.targets` adds the `dsym` symbol type only
when the target platform is iOS or Mac Catalyst.

**Workaround.** `UploadGnollHackMacDsymToSentry` runs after `UploadDebugInfoToSentry`. It
uploads libgnhsentry.dylib, whose symbol table names its functions, and the engine's
libgnollhackmac.dylib.dSYM, which `Build-AppleEngine.ps1` makes with `dsymutil` beside the
dylib, both with `sentry-cli debug-files upload -t dsym`. The `.dSYM` is uploaded only
when its arm64 UUID matches the dylib's; a mismatch or a missing `.dSYM` fails a strict
build.

**Verify removal.** Delete the target. Then:
- Build the macOS Avalonia Release package with `SENTRY_AUTH_TOKEN` set and
  `GnhSentryUpload=true`.
- Confirm in the build log that `UploadDebugInfoToSentry` uploads libgnollhackmac.dylib's
  `.dSYM` and libgnhsentry.dylib, and in Sentry that both debug files are present for the
  build.

Checks:
- 2026-11-05 | Sentry 6.12.1 | still-needed | Sentry.targets:198-199 limits dsym to ios and maccatalyst.
- 2026-11-16 | Sentry 7.0.0 | still-needed | Sentry.targets:208-209 at 7.0.0 still limits dsym in a standard managed build to ios and maccatalyst; no upstream issue found.
- 2026-11-27 | Sentry 7.1.0 | still-needed | Sentry.targets at 7.1.0 still limits dsym in a standard managed build to ios and maccatalyst; no upstream issue found.

## WA-SENTRY-0012: Sentry reports no Android process deaths other than native crashes and ANRs

- Status: active
- Added: 2026-11-14
- GnollHack version: 3.40 (440)
- Component: sentry-java
- Package: Sentry
- Defective version: Sentry 6.12.1 (sentry-android 8.60.0)
- Platforms: Android
- Upstream issue: https://github.com/getsentry/sentry-java/issues/3958
- Upstream status when added: unreported
- Upstream status: reported
- Last checked: 2026-11-27
- Code: `win/win32/xpl/GnollHackM/Platforms/Android/AndroidExitInfoReporter.cs` (`AndroidExitInfoReporter.ReportNewProcessDeaths`); `win/win32/xpl/GnollHackX/GnollHackX.Android/PlatformServiceAndroid.cs` (`PlatformService.CloseApplication`); `win/win32/xpl/GnollHackM/Platforms/Android/AndroidMemorySampler.cs` (`AndroidMemorySampler`); `win/win32/xpl/GnollHackM/Platforms/Android/MainApplication.cs` (`MainApplication.OnCreate`)
- Remove when: Sentry reports Android process deaths for low memory, signals and nonzero self-exits, GnollHack uses that release, and Verify removal passes.
- Related: WA-SENTRY-0010, WA-MAUI-0017

**Symptom.** When Android kills the app in the foreground for low memory, the process dies from a
signal without a tombstone, or it exits with a nonzero status, nothing reaches Sentry or Play Console.
The player sees the app close, and no report says why.

**Cause.** sentry-android's `ApplicationExitInfoHistoryDispatcher` reports an exit only through its
policies, and they match only `REASON_CRASH_NATIVE` (TombstoneIntegration), `REASON_ANR`
(AnrV2Integration) and its own MemoryLimiter deaths. No policy matches `REASON_LOW_MEMORY`,
`REASON_SIGNALED`, `REASON_EXIT_SELF` or the other reasons.

**Workaround.** `AndroidExitInfoReporter.ReportNewProcessDeaths`, started from `MainActivity.OnCreate`,
reads the exits Android recorded since the last report and sends each foreground or visible one,
other than native crashes and ANRs (which Sentry reports itself), user and package actions and clean
exits, as a warning message
`Android process exit info: <reason>` with the status, importance, description, memory and exit time.
`PlatformService.CloseApplication` sets a process state summary before it kills the process
(WA-MAUI-0017), and exits that carry it are skipped. A `SIGNALED` exit with signal 9 recorded before
the device first ran a build with the marker (the `AndroidExitInfoCloseMarkerSinceTimestamp`
preference, set on that build's first launch) is skipped, because such an exit cannot be told apart
from an exit through `CloseApplication`; it was reported as GNOLLHACK-JE. Each report carries
`exit.lmk_report_supported`, `Exit State Summary`, and `exit.description`, the description's key:
for a description that starts with AOSP's `[<subreason>]` bracket, the bracket and the first word
after it, otherwise the text up to its first colon or white space. A `REASON_OTHER` exit with a
description is grouped by that key as `other <key>`, so that vendor kills such as Xiaomi's
`OptimizationClean` (GNOLLHACK-JG), OxygenOS's `other [UNKNOWN] o-kill` (GNOLLHACK-KQ) and Sentry's
own `MemoryLimiter:` exits get separate issues. Each report is sent under the release of the build
that died, worked out from the installed package's update time and a history of the releases this
installation has run (the `AndroidExitInfoReleaseHistory` preference, at most 8, kept even when
Sentry is off); `exit.build` is that build's version, `older` when the exit predates the installed
build and the history does not cover it (the event then keeps the reporting build's release), or
`unknown`; `exit.reporter` is the version of the build that sent the report, whose code parsed the
snapshot; `exit.report_delay` is the time from the exit to the report, in buckets.
`AndroidMemorySampler`, started from
`MainApplication.OnCreate` before the app is created, keeps a `gs1` process state summary (game
state, the game's load age for its first 5 minutes, process age and startup milestone, memory
warnings, foreground state and background-save state (from the pause's request for the save
service on) with their ages and the last save's duration,
memory figures, and the longest .NET and Java garbage collection times of the last 10 minutes)
current every 15 s
outside a game, and during one at diagnostics spots (heavy: level change, game-menu close, the
loading-screen hide at game start, game end, backgrounding; light, at most every 15 s: prompt answers
and menu or text window closes), on each memory warning, on each startup milestone, and at each
lifecycle change and background-save step, with a full memory sample held back while a background
save is pending, and the report parses it into `exit.in_game`,
`exit.memory_warning`, `exit.snapshot`, `exit.startup`, `exit.gc_longest`, `exit.lifecycle`,
`exit.save`, `device.memory` and `Exit Snapshot` (on ANRs the same tags with the `anr.` prefix). A `SIGNALED` exit with signal 9 within 10 s of a close recorded in
the `AndroidExitInfoCloseRequestedTimestamp` preference is skipped too, in case Android refused the
marker.

**Verify removal.** With a Sentry release expected to report such deaths:
- Build an Android Debug build without this entry's tagged sites.
- Start a game, kill the process with `adb shell run-as <package> kill -9 <pid>`, and relaunch it.
- Confirm that Sentry has its own event for the death, with the reason and status, and none for an
  exit through the app's Exit button.

Checks:
- 2026-11-14 | Sentry 6.12.1 (sentry-android 8.60.0) | still-needed | In sentry-android-core 8.60.0, the only ApplicationExitInfoPolicy implementations are TombstonePolicy (reason 5), AnrV2Policy (6) and MemoryLimiterPolicy (17, or 13 with "MemoryLimiter:").
- 2026-11-15 | Sentry 6.12.1 (sentry-android 8.60.0) | still-needed | GNOLLHACK-JF: each of its 3 crash-native reports duplicated a tombstone event Sentry had already sent (GNOLLHACK-HJ, GNOLLHACK-FN), so the reporter now skips REASON_CRASH_NATIVE.
- 2026-11-16 | Sentry 7.0.0 (sentry-android 8.63.0) | still-needed | The only ApplicationExitInfoPolicy implementations at 8.63.0 are still TombstonePolicy, AnrV2Policy and MemoryLimiterPolicy; feature request getsentry/sentry-java#3958 is open.
- 2026-11-27 | Sentry 7.1.0 (sentry-android 8.65.1) | still-needed | 8.65.x adds no ApplicationExitInfoPolicy implementation (its only new main source file is AnrCulpritEventHelper); getsentry/sentry-java#3958 is still open.

## WA-SENTRY-0013: Sentry .NET 7 makes the native scope-sync and crashed-last-run options internal

- Status: active
- Added: 2026-11-16
- GnollHack version: 3.41 (441)
- Component: sentry-dotnet
- Package: Sentry, Sentry.Maui
- Defective version: Sentry 7.0.0
- Platforms: Windows, Linux, macOS
- Upstream issue: https://github.com/getsentry/sentry-dotnet/pull/5930
- Upstream status when added: reported
- Upstream status: released
- Fixed upstream in: https://github.com/getsentry/sentry-dotnet/pull/5930 (contained in Sentry 7.0.1; partial: `CrashedLastRun` stays internal)
- Last checked: 2026-11-27
- Code: `win/win32/xpl/GnollHackM/GHSentryOptionsInternals.cs` (`GHSentryOptionsInternals.TrySetNativeHooks`); `win/win32/xpl/GnollHackM/MauiProgram.cs` (`MauiProgram.CreateMauiApp`); `win/win32/xpl/GnollHackM/Platforms/Avalonia/GHAvaloniaSentry.cs` (`GHAvaloniaSentry.Init`)
- Remove when: Sentry .NET exposes a public way to set a scope observer, scope sync and the crashed-last-run check from a `UseSentry` callback and from `SentrySdk.Init`, GnollHack uses that release, and Verify removal passes; or WA-SENTRY-0003 is removed.
- Related: WA-SENTRY-0003

**Symptom.** Code that sets `SentryOptions.ScopeObserver`, `EnableScopeSync` or
`CrashedLastRun` does not compile against Sentry .NET 7. Without them, the sentry-native
that GnollHack starts itself (WA-SENTRY-0003) receives none of the managed scope, so its
native crash events lack the managed tags, extras and breadcrumbs, and the release-health
session of a run that crashed natively does not end as crashed.

**Cause.** Sentry .NET 7.0.0 makes the three options internal
(https://github.com/getsentry/sentry-dotnet/pull/5631, for
https://github.com/getsentry/sentry-dotnet/issues/4529); `IScopeObserver` stays public. The
SDK sets them only for its own native SDKs: the Android and Cocoa `SentrySdk` set scope sync
and their own observers, and `InitNativeSdk` sets all three only when Sentry's sentry-native
is enabled, which `SentryNative=false` prevents. Sentry .NET 7.0.1
(https://github.com/getsentry/sentry-dotnet/pull/5930) makes `ScopeObserver` and
`EnableScopeSync` `protected internal`, settable only inside a `SentryOptions` subclass, which
the Windows `UseSentry` callback does not get, and keeps `CrashedLastRun` internal.

**Workaround.** `GHSentryOptionsInternals.TrySetNativeHooks` sets the three through
`[UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_...")]` accessors to their internal
setters. It never throws: a missing member is recorded in `GHSentryOptionsInternals.Failure`,
and `MauiProgram.CreateMauiApp` on Windows and `GHAvaloniaSentry.Init` send one warning
message "Sentry options internals unavailable: ..." after Sentry starts.
`GHSentryOptionsInternalsTests` binds the accessors against the Sentry version in
`GnhSentryVersion`, so a renamed or removed setter fails the unit tests.

**Verify removal.** With a Sentry .NET release that has the public API, replace the
`TrySetNativeHooks` calls with it. Then:
- Build Windows and Linux Release builds of the game with a Debug engine, which has
  `#crashtest`.
- In wizard mode, run `#crashtest` with a segmentation fault on each, and confirm that the
  next start uploads a native crash event carrying the managed scope's extras, and that the
  release-health session ends as crashed.

Checks:
- 2026-11-16 | Sentry 7.0.0 | still-needed | Internal since PR #5631; UnsafeAccessor binding verified by GHSentryOptionsInternalsTests.
- 2026-11-18 | Sentry 7.0.1 | still-needed | PR #5930 makes ScopeObserver and EnableScopeSync protected internal; CrashedLastRun stays internal and the UseSentry callback has no subclass, so the accessors stay.
- 2026-11-27 | Sentry 7.1.0 | still-needed | ScopeObserver and EnableScopeSync are still protected internal and CrashedLastRun internal, unchanged from 7.0.1; GHSentryOptionsInternalsTests passed against 7.1.0.

## WA-SENTRY-0014: Sentry .NET never ends a desktop session on exit

- Status: active
- Added: 2026-11-30
- GnollHack version: 3.48 (448)
- Component: sentry-dotnet
- Package: Sentry, Sentry.Maui
- Defective version: Sentry 7.1.0
- Platforms: Windows, Linux, macOS
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-11-30
- Code: `win/win32/xpl/GnollHackM/MauiProgram.cs` (`MauiProgram.CreateMauiApp`); `win/win32/xpl/GnollHackM/Platforms/Avalonia/AvaloniaDesktopProgram.cs` (`AvaloniaDesktopProgram.Main`)
- Remove when: GnollHack uses a Sentry release whose process-exit handling ends the session as exited on desktop, and Verify removal passes.
- Related: https://github.com/getsentry/sentry-dotnet/pull/5863

**Symptom.** On Windows (MAUI and Avalonia), Linux and macOS nearly every session is reported as
`abnormal` in Release Health, with no crash or error behind it.

**Cause.** `AppDomainProcessExitIntegration` disposes the hub on process exit, and `Hub.Dispose`
flushes without calling `EndSession`. The persisted `.session` file survives, and the next start
recovers it as `Abnormal`, since it has no pause timestamp. Only the Android and Cocoa lifecycle
trackers pause sessions (sentry-dotnet PR #5863). A `ProcessExit` handler of GnollHack's own runs
after Sentry's, once the hub is disposed, so it cannot end the session.

**Workaround.** `GHApp.EndSentrySession` ends the session in the Windows MAUI `window.Closed`
handler and in `AvaloniaDesktopProgram.Main` before `Environment.Exit`; Sentry's own process-exit
handler then sends it. The in-app Exit button ends it in `MainPage.CloseApp` on every flavor, which
is ordinary API use and untagged.

**Verify removal.** Remove both tagged calls, keeping the one in `MainPage.CloseApp`. Build the
Windows MAUI flavor and the Avalonia Linux flavor. On each, start the game, close the window,
start it again and close it. In Sentry, the release of that build must show no `abnormal`
session among those runs.

Checks:
- 2026-11-30 | Sentry 7.1.0 | still-needed | Read in the 7.1.0 source: Hub.Dispose has no EndSession call.