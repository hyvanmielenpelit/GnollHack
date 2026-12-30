# GnollHack Project Rules

These rules apply to all AI-assisted development on the GnollHack codebase.

## Project Overview

GnollHack is a turn-based roguelike game derived from NetHack 3.6.2. It consists of:
- A **C core** game engine (~120 source files in `src/`, ~114 headers in `include/`)
- A **.NET MAUI** graphical frontend (C#/XAML targeting Android, iOS, Windows)
- A **native bridge** connecting C and C# via P/Invoke callbacks (`win/win32/xpl/libshare/`)
- **Build-time utilities** (`makedefs`, `levcomp`, `dgncomp`, `dlb`) that compile game data

## C Code Style

Refer to [DEVEL/code_style.txt](../DEVEL/code_style.txt) for the complete guide.

### Required C Style Conventions (C99 & ALLMAN)
AI Agents MUST adhere strictly to the following:
- **Brace placement**: **Strict Allman style** — the opening brace MUST go on its own line for both functions and control statements (`if`, `for`, `while`). Legacy NetHack files may still use K&R brace placement in places; convert to Allman when touching such code.
- **Variables**: May be declared close to where they are first used, not only at the top of a block. However, prefer C89-style `for`-loop declarations (variable declared before the loop) because some compilers may warn on loop-scoped declarations. Loop-scoped declarations are not banned but should be avoided when practical.
  - *Preferred*: `int i;` (before the loop) ... `for (i = 0; i < 5; i++)`
  - *Acceptable but may warn*: `for (int i = 0; i < 5; i++)`
  - *BAD*: declaring variables in a condition: `if (int x = foo())`
- **Function definitions & prototypes**: Use standard ANSI C prototypes (e.g. `void foo(int x)`). Do not use legacy K&R declarations.
- **Indentation**: 4 spaces, NO tabs. 120 characters maximum width.
- **Naming**: `snake_case` for functions/variables. `ALL_CAPS_WITH_UNDERSCORES` for macros/enums.
- **Switch/case**: `case` labels unindented within `switch`
- **Single-statement bodies**: Both braced and unbraced forms are acceptable; use whichever is clearer. Do not use the comma operator to combine multiple assignments in a single-statement body.
- **Comments**: `/* */` is the preferred comment style. `//` may be used for commenting out code or for quick inline notes about old values, but do NOT use `//` for regular documentation or explanatory comments.
- **long long**: Allowed. Used throughout the codebase for 64-bit values.
- **Banned C99 features**: Variable-length arrays (VLAs) are BANNED. 
- **Discouraged C99 features**: Designated initializers, compound literals, variadic macros, `restrict`, `_Pragma`, flexible array members, `<stdbool.h>`, and `inline` should be avoided (see code_style.txt for details).
- **Static state must be resettable**: the engine is a library that runs many games in one process, so a static variable keeps its value into the next game. Define every non-`const` static at **file scope**, never as a `static` local inside a function (except `static char` buffers that are a return value), and reset it to its initial value in that file's `reset_<name>()` function. If the file has none, add one, declare it in `include/extern.h`, and call it from `reset_remaining_static_variables()` in `src/end.c`. Such a return buffer (`static char buf[BUFSZ];`) needs no reset, because every call rewrites it before returning it; it is legacy code inherited from NetHack, acceptable as such, but new code does not normally add one. Details are in the `nethack_c_core` skill.

## C# / .NET Conventions
- **Pure C# naming**: PascalCase for public members, camelCase for locals (standard C# conventions)
- **Interop struct fields**: Use `snake_case` to match the C side (e.g., `animation_name`, `number_of_tiles`, `layer_flags`)
- **Interop enums and defines**: Use `ALL_CAPS_WITH_UNDERSCORES` to match C `#define`s and enum values (e.g., `LAYER_FLOOR`, `MENU_FLAGS_IS_HEADING`). The enum type name itself also uses `snake_case` on the C# side (e.g., `layer_types`) for interop consistency.
- Always marshal UI updates to the main thread via `MainThread.BeginInvokeOnMainThread()`
- P/Invoke strings: engine **text** uses `[MarshalAs(GHConstants.GHStringMarshallingType)]` (UTF-8) and is read with `GHUtils.PtrToEngineString`; **file paths** the engine opens use `[MarshalAs(UnmanagedType.LPStr)]`, because the narrow C runtime reads them in the process ANSI code page, and on Windows they are checked with `GHWindowsCodePage.CanMarshalPath` before the call. The Windows manifests set that code page to UTF-8 (`activeCodePage`)
- Shared code between GnollHackM and GnollHackX uses `<Compile Include>` file-linking, NOT project references
- **File-linked platform code**: GnollHackM also compiles platform-specific `.cs` files from legacy `GnollHackX.Android/` and `GnollHackX.iOS/` directories via `<Compile Include>` (within platform-conditioned `<ItemGroup>` blocks). These files may import platform-specific NuGet packages (e.g., `Xamarin.Google.Android.Play.Core` for in-app reviews). When evaluating NuGet dependencies in `GnollHackM.csproj`, always check file-linked sources in `GnollHackX.*` directories — not just `GnollHackM/` itself.

## File Indentation Standards

The `.editorconfig` at the repository root enforces these indentation rules. AI agents **MUST** follow them:

| File Type | Indent | Notes |
|-----------|--------|-------|
| `.c`, `.h`, `.cpp`, `.hpp`, `.l`, `.y` | **4 spaces** | C/C++ source, headers, Lex/Yacc |
| `.cs` | **4 spaces** | C# source |
| `.xaml` | **4 spaces** | XAML layouts |
| `.csproj`, `.vcxproj`, `.proj` | **2 spaces** | MSBuild project files |
| `.props`, `.targets` | **2 spaces** | MSBuild property/target sheets |
| `.xml`, `.config`, `.manifest`, `.resx` | **2 spaces** | XML configuration files |
| `.json` | **2 spaces** | JSON configuration |
| `.yaml`, `.yml` | **2 spaces** | YAML (tabs are forbidden by spec) |
| `.sln` | **Tabs** | Visual Studio solution files |

> **⚠️ Common mistake**: MSBuild project files (`.csproj`, `.vcxproj`, `.props`, `.targets`, `.proj`) use **2 spaces** per indent level — never tabs or 4 spaces. This matches the convention used by Visual Studio, `dotnet new`, and official Microsoft repositories.


## BOM (Byte Order Mark) Policy

| File Type | BOM | Reason |
|-----------|-----|--------|
| `.sln` | **WITH BOM** (`utf-8-bom`) | VS solution parser requires it |
| `.vcxproj`, `.vcxproj.filters` | **WITH BOM** (`utf-8-bom`) | VS C++ project serializer convention |
| All other files | **No BOM** (`utf-8`) | Industry standard |

> **⚠️ Important**: AI agents must **never** add a UTF-8 BOM (`EF BB BF`) to files they create or modify, except for `.sln`, `.vcxproj`, and `.vcxproj.filters` files. Most AI tools create BOM-less UTF-8 by default, which is correct. If you encounter a file with an unexpected BOM, remove it. The `.editorconfig` enforces `charset = utf-8` (no BOM) globally with explicit `charset = utf-8-bom` overrides only for `.sln`, `.vcxproj`, and `.vcxproj.filters`.


## Line Ending Policy

Git stores all text files with **LF** line endings in the repository. On checkout, `core.autocrlf = true` converts to the OS-native format (CRLF on Windows, LF on Linux/macOS). A `.gitattributes` file with `* text=auto` enforces this for all contributors regardless of their local Git configuration.

> **⚠️ AI agents frequently produce incorrect line endings.** Pay attention to line endings when creating or modifying files:
>
> - On **Windows**, write files with **CRLF** line endings (the OS default). Git normalizes to LF on commit automatically.
> - On **Linux/macOS**, write files with **LF** line endings (the OS default).
> - **Exception — `.sln`, `.bat`, `.cmd`**: These must **always** be CRLF, even on Linux, because their Windows-native parsers require it.
>
> **Detect before you edit — do not guess from the OS:**
>
> ```bash
> git ls-files --eol <path>   # i/ = index, w/ = working tree (w/crlf or w/lf)
> ```
>
> Without git, use `od -c <path> | head -3` and look for CR bytes.
>
> **Do NOT use `grep`, `head`, or `file` to detect CR.** Git Bash/MSYS and WSL
> open files in text mode and strip CR, so these report LF for a CRLF file —
> silently, with no error. Acting on that produces a file with mixed line
> endings, which is worse than either convention.
>
> When modifying an **existing** file, match whatever `w/` reports, regardless of
> the OS. Use the OS default only when creating a **new** file. Never mix
> conventions within a single file.
>
> **Common mistake**: Creating or modifying a shell script (`.sh`) and mixing line endings within the file. A CRLF shebang (`#!/bin/bash\r`) causes `bad interpreter: No such file or directory` on Linux/WSL. Git normalizes on commit, so the repository always holds LF.
>
> **How `.sh` is handled in this repo**: `.sh` files are deliberately left under
> the default `* text=auto` rule — CRLF in a Windows working tree, LF in a
> Linux/WSL one, LF in the repository. This is correct and should **not** be
> "fixed" with an `eol=lf` attribute. The scripts the build actually executes
> inside WSL from the Windows tree (`createassetpack.sh`) are passed through
> **`dos2unix` first**, in the `makedefsdroid.vcxproj` build command, together
> with the `dat/` text files. **Do not remove those `dos2unix` calls** — they
> look redundant but are what keeps a Windows checkout working under WSL.
>
> **Why AI agents get this wrong**: Git stores all text files with **LF** internally. When AI tools read code from the Git object store (`git show`, `git cat-file`), GitHub API, or `raw.githubusercontent.com`, they receive **LF** line endings — even on Windows. The AI then reproduces those LF endings in its output. On Windows, the correct behavior is to write **CRLF** to the working tree and let Git normalize back to LF on commit. Do not blindly copy line endings from Git/GitHub source data.


## Key Terminology

| Term | Meaning |
|------|----------|
| Glyph | An integer index representing a visual symbol (monster, object, terrain, effect) |
| Tile | A specific graphic image from a tileset sheet, mapped from a glyph |
| Soundset | A collection of sound effect assignments for a monster, object, or event |
| Layer | A rendering layer in the tile display system (background, floor, feature, monster, object, etc.) |
| Window Procs | The callback interface (`struct window_procs`) connecting the C core to a display frontend |
| nhdat | The bundled game data archive file created by the `dlb` utility |
| .des file | A human-readable level description file compiled by `levcomp` into binary `.lev` files |
| makedefs | Build utility that generates header files and data databases from source text |

## File Organization

| Area | Location |
|------|----------|
| C source | `src/` |
| C headers | `include/` |
| Game data sources | `dat/` |
| Build utilities | `util/` |
| MAUI app project | `win/win32/xpl/GnollHackM/` |
| Shared C# code | `win/win32/xpl/GnollHackX/GnollHackX/` |
| Android platform code (file-linked) | `win/win32/xpl/GnollHackX/GnollHackX.Android/` |
| iOS platform code (file-linked) | `win/win32/xpl/GnollHackX/GnollHackX.iOS/` |
| FMOD audio wrappers (file-linked) | `win/win32/xpl/GnollHackX/GnollHackX.FMOD/` |
| Native bridge (C) | `win/win32/xpl/libshare/` |
| Native bridge (C#) | `win/win32/xpl/GnollHackX/GnollHackX.Common/GnollHackService.cs` |
| VS solution | `win/win32/vs/GnollHack.sln` |
| Dev documentation | `DEVEL/` |
| Workaround and known-issue register | `DEVEL/workarounds/` |
| Developer runbook guide | `DEVEL/guides/developer_runbooks.md` |

## Build Prerequisites

- Visual Studio 2026 with C++ Desktop (v143 build tools) and .NET MAUI workloads
  - `GnollHack.sln` also contains the legacy Xamarin projects `GnollHackX.Android`, `GnollHackX.Android.Bindings` and `GnollHackX.iOS`, which VS 2026 cannot build: it has no Xamarin. The `MauiAndroid`, `MauiAll`, `Linux`, `macOS`, `iPhone` and `x64` solution platforms skip them; `Any CPU` (the usual full build of every library, which also needs the Mac), `Android+Windows` and `ARM64` need Visual Studio 2022, or VS 2026 with those projects unloaded (IDE only; a command-line build ignores unloading).
- The .NET SDK and workload set pinned by `win/win32/xpl/GnollHackM/global.json`, which may be a preview or release candidate
- The .NET MAUI workload. Building from the command line rather than the Visual Studio IDE requires installing it explicitly: `dotnet workload install maui`
- Windows SDK — install the versions the projects actually target. Check `WindowsTargetPlatformVersion` in the `.vcxproj` files under `win/win32/vs/` (currently the Windows 11 SDK, not the Windows 10 SDK) and the Windows target framework moniker in `GnollHackM.csproj`. Do not assume a fixed version; these move.
- For Android: Android SDK with NDK
- For iOS: Mac build host with Xcode
- **External assets** (tilesets, sound banks, secrets file) must be obtained from separate repositories — see the `build_pipeline` skill for full details
- **For Android and iOS builds**: WSL with SSH service running (`sudo service ssh start`) and configured in VS Connection Manager is required before building `GnollHack.sln`, as `dlbdroid` generates the `nhdat` game data archive inside WSL
- **For iOS builds**: the C++ library (`gnollhackios.vcxproj`) is built on the Mac over SSH, which needs key-based login to the host alias `gnollhack-mac`, whose `HostName` in `%USERPROFILE%\.ssh\config` is the only place the Mac's address is entered (wiki page `Development/Set Up SSH Access to the Mac for Native Libraries`) and Xcode on the Mac; `Pair to Mac` is separately needed for the .NET MAUI project (`GnollHackM.csproj`). See the `build_pipeline` skill.
- **For macOS builds**: the same SSH access builds `libgnollhackmac.dylib` (`gnollhackmac.vcxproj`) with the `macOS` solution platform, which also runs the WSL data pipeline. The macOS flavor of the Avalonia port (`-r osx-arm64`) is packaged on the Mac over SSH by `Platforms/MacOS/Packaging/Build-MacPackage.ps1` as `GnollHack.app`, a DMG and Steam depot content, and is released on Steam. A release needs the Developer ID signing keychain and notarization profile on the Mac, set up once by a person (wiki page `Development/Build Instructions for Avalonia macOS Version on Windows`); see the `build_pipeline` skill.

## Implementation Plans

**Non-trivial tasks require a written implementation plan, approved by the user before any file is modified.**

A plan is **required** when a task meets any of these:
- It touches **more than one file**, or more than one subsystem (C core, native bridge, MAUI frontend, build utilities, game data)
- It crosses a **build regeneration boundary** (`makedefs`, `levcomp`, `dgncomp`, `dlb`, `makedefsdroid`)
- It adds or changes a **C-to-C# interop** struct, enum, or callback
- It is a refactor, a new feature, or anything the user describes as large or non-trivial

A plan is **not** required for single-file fixes, typo and comment corrections, answering questions, or read-only investigation. When in doubt, write one — a rejected plan is cheap, a wrong cross-layer change is not.

### Plan and Document Delivery

Plans, reviews, analyses, and reports are delivered as Markdown files in the shared
`plans` repository, under `hyvanmielenpelit/GnollHack/YYYY-MM-DD/task_name/` — **not**
inside this repository. If that repository cannot be reached, the fallback is this
**main** repository's `.plans/YYYY-MM-DD/task_name/` — this repository's when GnollHack is
the main repository, which it usually is here. It is usable **only because `.plans/` is
gitignored**, which Git confirms with `git check-ignore -q .plans`, and the agent must
**say so** when it falls back. Where `.plans/` is not ignored, or the main repository is
another one this session cannot write to, the plan stays in the chat and no file is
written.
The root resolution order, naming scheme, `_v<N>` versioning and harmonization rules,
follow-up rounds, the commit protocol, and the reconciliation with each harness's own
plan mode or artifact directory are specified in the `client_implementation_planning`
skill — read it rather than a summary.

**Wait for explicit user approval before editing any file**, and always print the
plan's file path. If the plan turns out to be wrong during implementation, stop
and re-confirm rather than silently diverging from what the user approved.

### Developer Runbooks

Anything finished work leaves a person beyond the commit -- manual and device tests, builds only a
person can run, upstream reports to file, work for another developer, checks after a release -- goes
in a **Developer Runbook** beside the plan (`developer_runbook_v<N>.md`), with its status in the
walkthrough's `## Runbook status` table, never only in a chat message or a private memory. That
holds for a fix made with no plan too. **Ask for the fewest checks that could show the change is wrong:
one for a trivial change, at most three for an ordinary one, at most five for a large one.** Follow the
`client_developer_runbook` skill. To list every open step:

`& C:\hmp\SharedAgentSkills\tools\Get-OpenRunbookSteps.ps1 -Scope hyvanmielenpelit/GnollHack`

### Subagent Use and Pair Programming

Every implementation plan **MUST** include a **Subagent Use** section. Read the full guidelines in the [client_subagent_guidelines skill](../.agents/skills/client_subagent_guidelines/SKILL.md) before creating any plan. Key points:

- **Always document** whether subagents are needed — default to `standard` for well-specified plan steps; escalate to `deep` for ambiguous or cross-layer work (common here); use `mechanical` only when the subagent decides nothing
- **Human task assignments are the rare exception** — only for very extensive cut-and-paste moves where AI would likely fail and waste tokens
- **No two agents may edit the same file concurrently** — plan file assignments to avoid conflicts
- **Respect build dependency chains** — do not parallelize across `makedefs` / `levcomp` / `makedefsdroid` regeneration boundaries
- **Never overwrite uncommitted changes** without explicit user permission — ask the user to commit first if corruption risk exists
- **Do NOT read the plans repository or `.plans/` during research** — old and superseded plans corrupt analysis, and the shared store puts other repositories' plans one directory away; never read another repository's scope, and subagents must not read either location unless the orchestrator explicitly directs them to a specific file (see the `client_implementation_planning` skill)
- **Never commit or push in this repository** — the shared `plans` repository is the only one an agent may commit to; that includes the `.plans/` fallback, which is gitignored anyway

## Skill Naming

Skills in this repository use the **`client_`** prefix -- GnollHack is the real client of
the MobileGnollHackLogger server. Canonical bodies live in
`.agents/skills/<underscore_name>/SKILL.md`; the `.claude/skills/<kebab-name>/` stubs are
**generated** by `SharedAgentSkills\tools\sync_stubs.ps1` and must never be hand-edited.

> [!IMPORTANT]
> **Never use the `server_` prefix here.** It is reserved for **MobileGnollHackLogger**,
> the server side of the same system. A `server_` skill in this repository would point a
> triggering agent at the wrong codebase entirely.

## Important Warnings

- **Do NOT hand-edit auto-generated files**: `include/date.h`, `include/onames.h`, `include/pm.h`, `include/vis_tab.h`, `include/animoff.h`, `include/animtotals.h`, `src/vis_tab.c`
- **Do NOT modify `nhdat` directly**: It is a packaged archive rebuilt by `dlb`
- **The `binary/` directory** is NOT the build output directory; build output goes to `bin/$(Configuration)/$(Platform)/`
- **Preserve existing comments and documentation** in all files unless explicitly asked to change them
- **XAML Source of Truth**: The **page and control** XAML files in `GnollHackM/` are **auto-generated** from `GnollHackX/GnollHackX/` by the `makedefsdroid` build step — 33 files, 7 controls and 26 pages. **Always edit those in the GnollHackX source**, never directly in GnollHackM. After modifying any such XAML file, first try to regenerate the MAUI XAML yourself by building the `makedefsdroid` project (locate MSBuild via `vswhere.exe`, then run `& $msbuild win/win32/vs/makedefsdroid.vcxproj /t:Build /p:Configuration=Debug /p:Platform=x64`). If that fails, ask the user to build it. The GnollHackM build will fail to find `x:Name` references from new XAML elements until this regeneration happens.
  - **Exception — app-level XAML is NOT generated** and has no GnollHackX source. Edit these directly in `GnollHackM`: `App.xaml`, `AppShell.xaml`, `Resources/Styles/Colors.xaml`, `Resources/Styles/Styles.xaml`.
  - **Adding a new page or control requires a `makedefsdroid.vcxproj` edit.** The transform is a hardcoded per-file list, not a wildcard — a new XAML file produces no MAUI output until a matching `<PropertyGroup>` + `<WriteLinesToFile>` block is added. See the `maui_frontend` skill for a template.
- **XAML WidthRequest / HeightRequest double-space convention**: In GnollHackX XAML (the Xamarin source), `makedefsdroid` converts `WidthRequest  =` (two spaces before `=`) into `MaximumWidthRequest=` and `HeightRequest  =` into `MaximumHeightRequest=` for GnollHackM. **Two equally critical mistakes** to avoid:
  1. **NEVER write `MaximumWidthRequest=` or `MaximumHeightRequest=`** in GnollHackX XAML — these do not exist in Xamarin.Forms and will not compile. Use `WidthRequest  =` / `HeightRequest  =` (two spaces before `=`) instead.
  2. **NEVER write `WidthRequest=` or `HeightRequest=` (no extra spaces)** when the intent is `MaximumWidthRequest` on the MAUI side — this produces a plain `WidthRequest` in GnollHackM, causing elements to be overly wide or tall. You MUST use the two-space form (`WidthRequest  =` / `HeightRequest  =`) to get the `Maximum` version.
  3. **Four files are exempt** because their `makedefsdroid.vcxproj` blocks omit the replacement: `Controls/CustomImageButton.xaml`, `Controls/LabeledImageButton.xaml`, `Controls/SimpleImageButton.xaml`, `Controls/SwitchableCanvasView.xaml`. In those, the two-space form survives into the generated MAUI XAML and will not compile — use the plain one-space form, or add the replacement to that file's block.
  4. **`HorizontalOptions  =` behaves the same way**: in files whose block includes it, `HorizontalOptions  ="Center"` becomes `HorizontalOptions="Fill"` in GnollHackM. Use the plain one-space form unless you want that override.
  5. **`CornerRadius ="0"` (a space before `=`) removes the stroke**: in files whose block converts `<Frame>` to `<Border>`, it becomes `StrokeThickness="0" StrokeShape="Rectangle"`, where `CornerRadius="0"` gives `StrokeThickness="1"`. `GamePage.xaml` uses it for the borderless `FadeFrame` and `FadeFrameAtStart`.
- **Do NOT hardcode version numbers in AI skills**: NuGet package versions, SDK build numbers, game version strings, and platform minimum OS versions change frequently. AI skills (`.agents/skills/`) must reference the source-of-truth files (e.g., `GnollHackM.csproj` for NuGet and target framework versions, `include/date.h` for game version) rather than embedding specific version strings that will drift out of date.
- **Record every third-party workaround in `DEVEL/workarounds/`**: adding, changing, re-checking, or removing a workaround for a defect or limitation in MAUI, SkiaSharp, the .NET runtime, Android, iOS, WinUI, Avalonia, CEF, FMOD, Sentry, or any other third-party component updates its register entry and its `WORKAROUND(WA-...)` code tag in the same change, and runs `DEVEL/workarounds/Test-WorkaroundRegister.ps1`. A third-party defect that GnollHack cannot work around is recorded there too, as a `KI-` known issue with no code tag, once its cause is attributed. Upgrading a package, SDK, or workload re-checks that component's entries. Follow the `client_workarounds` skill.
- **Every setting needs a description**: a change that adds or renames a setting on the Settings page adds or renames its entry in `_settingDescriptions` in `SettingsPage.xaml.cs`, keyed by the exact label text, in the same change. A missing entry causes no error; the setting just has no tooltip and no info popup. Say in it when the setting has no effect, such as on a portrait screen. The full checklist is in the `maui_frontend` skill.
- **Test gamepad work on a real device**: a change to what a game controller does or shows is not verified until it has been tested on a device. Shared controller code is tested on the primary device, the Steam Deck through the Avalonia Linux build; code specific to one platform is tested on that platform's device and needs no Deck. An unavailable device is reported as an outstanding test, never waived by an agent; an Xbox controller on the non-shipping Avalonia Windows build is a backup for a Deck test, not a replacement. Follow the `client_gamepad_testing` skill.
