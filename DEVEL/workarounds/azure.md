# Azure SDK Workarounds

- Component: Azure SDK for .NET and MSAL.NET (Azure.Core, Azure.Storage.Blobs, Microsoft.Identity.Client)
- Upstream: https://github.com/Azure/azure-sdk-for-net, https://github.com/AzureAD/microsoft-authentication-library-for-dotnet
- ID prefix: WA-AZURE

Entries follow the schema in [README.md](README.md). Append workarounds before the
`<!-- known-issues -->` line if there is one, otherwise at the end of the file, and known
issues at the end of the file. Never renumber or reuse an ID.

<!-- entries -->

## WA-AZURE-0001: Azure.Core brings MSAL's exported sign-in activities into the app

- Status: active
- Added: 2026-12-12
- GnollHack version: 3.56 (456)
- Component: Azure SDK for .NET and MSAL.NET
- Package: Azure.Core, Microsoft.Identity.Client
- Defective version: Azure.Core 1.65.0 (depends on MSAL since 1.53.0), Microsoft.Identity.Client 4.92.0
- Platforms: Android
- Upstream issue: none
- Upstream status when added: unreported
- Upstream status: unreported
- Last checked: 2026-12-12
- Code: `win/win32/xpl/GnollHackM/Platforms/Android/AndroidManifest.xml` (`microsoft.identity.client` activities)
- Remove when: Azure.Core no longer depends on Microsoft.Identity.Client, or MSAL no longer declares these activities through `[Activity]` attributes, and Verify removal passes.
- Related: 34fe85853, 39f6f6ef8

**Symptom.** The Android manifest declares MSAL's `BrowserTabActivity` and
`AuthenticationActivity` as `android:exported="true"` with no intent filter, and its
`AuthenticationAgentActivity` as not exported. Any app on the device can start the two
exported ones by component name. GnollHack never signs in with MSAL.

**Cause.** Since 1.53.0 `Azure.Core` includes the `Azure.Identity` credential types and
depends on `Microsoft.Identity.Client`, which `Azure.Storage.Blobs` 12.30.2 cannot avoid: it
requires `Azure.Core` 1.60.0 or newer. MSAL's Android assembly declares its activities with
`[Activity]` attributes, and .NET for Android adds every such type to the app's manifest.

**Workaround.** `AndroidManifest.xml` lists the three activities by their compat names with
`tools:node="remove"`. .NET for Android then generates no element for them, and its
`ManifestMerger` task deletes the marked elements after `manifestmerger.jar` runs. The
assemblies are unchanged. The `GNHMAN001` build warning reports any exported component that is
not in `GnhAndroidExportedComponents` in `GnollHackM.csproj`.

**Verify removal.** Remove the three `<activity ... tools:node="remove" />` elements and their
tag. Build with `dotnet build GnollHackM.csproj -c Release -f net11.0-android
-p:GnhSentryUpload=false` in `win/win32/xpl/GnollHackM`, then search
`obj/Release/net11.0-android/android/AndroidManifest.xml` for `BrowserTabActivity`,
`identity.client` and `AuthenticationAgentActivity`. If none is found, the workaround is no
longer needed.

Checks:
- 2026-12-12 | Azure.Core 1.65.0, Microsoft.Identity.Client 4.92.0 | still-needed | Merged Release manifest lists all three activities without the workaround.
