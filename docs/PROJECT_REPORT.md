# PixWright — Image Converter & Compressor

> Historical engineering report from the initial build. Names, URLs and checksums below predate the final PixWright release and are kept for the record; the public README and [RELEASE_NOTES](RELEASE_NOTES.md) describe the current release.

**A complete Windows desktop app** for converting, compressing and resizing JPG, PNG, WebP and BMP images locally on the user's PC — built with C#, WPF, .NET 8 (x64) and SkiaSharp (plus optional WebView2 / Microsoft Store monetization code that is disabled in the distributed Direct Edition).

- **Free to download and use.** All image conversion, compression, resizing and batch processing features are included.
- **Distributed build = Direct Edition (free, no ads, no purchases):** advertising and Microsoft Store purchases are disabled by configuration (`packaging\direct-edition\pixwright.config.json`). There is no consent dialog, no ad slot, no WebView2 ad profile, no Premium button and no Store calls. Every image tool is free.
- **Store/Premium code is retained but dormant:** the AdsJumbo banner and the €1.99 "PixWright Premium - Remove Ads Forever" Microsoft Store add-on remain in the codebase behind `advertising.enabled` / `store.enabled` flags. The owner decided not to publish on the Microsoft Store, so the distributed build disables them. No real ad impressions, purchases, revenue or Store submission were made or fabricated.
- **100% local image processing.** Images are never uploaded; originals are never deleted, moved or modified.

---

## Deliverables and exact locations

| Deliverable | Location |
|---|---|
| **Project root** | `C:\Users\matja\Documents\PixWright` |
| **Working Release application (portable folder)** | `C:\Users\matja\Documents\PixWright\dist\PixWright\` |
| **Executable (self-contained x64)** | `C:\Users\matja\Documents\PixWright\dist\PixWright\PixWright.exe` (≈ 78 MB; no .NET install required) |
| **MSIX package (dev-signed, placeholder identity)** | `C:\Users\matja\Documents\PixWright\dist\PixWright-1.0.0.0-x64.msix` |
| **Portable ZIP (published Direct Edition)** | `C:\Users\matja\Documents\PixWright\dist\PixWright-1.0.0-win-x64-portable.zip` |
| **Complete source archive** | `C:\Users\matja\Documents\PixWright\dist\PixWright-1.0.0-source.zip` |
| **Checksums** | `C:\Users\matja\Documents\PixWright\dist\SHA256SUMS.txt` |
| **Published download links** | `C:\Users\matja\Documents\PixWright\dist\PUBLISHED_LINKS.txt` |
| **Direct Edition config (ads + Store disabled)** | `packaging\direct-edition\pixwright.config.json` |
| **Solution** | `C:\Users\matja\Documents\PixWright\PixWright.sln` |
| **User manual** | `docs\USER_MANUAL.md` |
| **Privacy policy** | `docs\PRIVACY_POLICY.md`, `docs\privacy-policy.html`, in-app `PrivacyPolicy.html` |
| **Third-party licenses** | `docs\THIRD_PARTY_LICENSES.md`, `docs\licenses\`, in-app `ThirdPartyNotices.txt` + `Licenses\` |
| **Monetization setup guide** | `docs\MONETIZATION_GUIDE.md` |
| **Store submission checklist** | `docs\STORE_SUBMISSION_CHECKLIST.md` |
| **Store listing copy & assets** | `docs\STORE_LISTING.md`, `assets\store\` |
| **Test report (actual results)** | `docs\TEST_REPORT.md`, evidence in `docs\test-results\` |
| **Architecture notes** | `docs\ARCHITECTURE.md` |
| **Release notes** | `docs\RELEASE_NOTES.md` |
| **Real app screenshots** | `assets\screenshots\` (raw captures) and `assets\store\screenshots\` (1920×1080 Store-framed) |

---

## What is implemented

### Image processing (Core, SkiaSharp)
- Real decode/encode for **JPG/JPEG, PNG, WebP and BMP** in every direction (BMP output via PixWright's own 24-bit encoder).
- **Compression:** quality 1–100 with presets Maximum Quality (100), High Quality (90), Balanced (80), Small File (60), Maximum Compression (30). PNG is lossless.
- **Resizing:** custom width/height (aspect-ratio lock or exact), percentage, presets **Email (1280×1280), Website (1920×1920), Social Media (1080×1080), HD (1280×720), Full HD (1920×1080), 4K (3840×2160)** (fit-within boxes, no cropping). **No upscaling unless explicitly allowed.**
- **Transparency:** PNG/WebP preserve alpha; JPG/BMP flatten onto white (default) or a user-chosen/custom `#RRGGBB` background colour.
- **EXIF orientation** applied to pixels (all 8 orientations); metadata stripped from outputs.
- **Batch processing:** per-file and overall progress, cancel (keeps completed outputs, removes temp files), skip invalid files with clear error messages, responsive UI.
- **File safety:** originals never overwritten; safe unique names (`_pixwright`, ` (2)`, …); Unicode filenames; reserved-name handling; atomic temp-file writes; output folder selectable.
- **Before/After preview:** real output thumbnail, dimensions, **actual output file size** and real bytes/percentage saved (never fabricated; `≈` estimates are replaced after conversion).

### Dashboard & UI (WPF, English)
- Modern polished light theme + real Dark theme with dark title bar; white cards, soft borders, purple/blue accent, rounded controls, custom icon/logo.
- Drop zone, **Add Images**, **Add Folder** (top-level only, never recursive scanning), **Clear Queue**, multi-select, remove selected, per-row remove.
- Queue columns: thumbnail, filename/folder, original type, dimensions, estimated/real size, output format, status (+ per-row mini progress), remove.
- Left Output Settings card: format, quality slider + presets, resize controls, output folder, JPG/BMP background colour, Reset.
- Settings window: **General** (language, theme, output folder, default format), **Compression** (quality, default resize behavior, aspect lock, upscaling), **About** (version, publisher, support, privacy policy, licenses, check-for-updates info); the **Advertising** tab (consent, Premium status/restore, Debug-only dev test mode) exists only when ads or Store purchases are enabled — it is hidden in the distributed Direct Edition.
- Accessibility labels + AutomationIds; keyboard-focus styling; UIA-driven tests pass 16/16 steps.

### Advertising (AdsJumbo via WebView2 — dormant in the Direct Edition)
- `Microsoft.Web.WebView2` + AdsJumbo web ad page `https://adsjumbo.com/ad.php?size=728x90&app={appId}` (the current official .NET 8 WPF pattern from <https://github.com/AdsJumbo/AdsJumbo.com>; obsolete .NET Framework NuGet not used).
- Modular `AdvertisingService` + pure `AdPolicy` state machine: hidden for Premium, hidden while processing, consent required first, dev placeholder when not live-configured, hides on `noad`/network failure/timeout/missing runtime.
- Clicks/external navigations open in the default browser; WebView2 locked down (no DevTools/context menu/accelerators/status bar/zoom/autofill), dedicated profile `%LOCALAPPDATA%\PixWright\WebView2`, source-origin validation, 60 s refresh only while loaded/active/free/consented.
- No image/file information ever sent to ads. Works offline. Zero real ads requested in development.
- **Development placeholder** clearly states live ads are not active and no requests are sent (not a fake ad).

### Premium & Microsoft Store integration (dormant in the Direct Edition)
- Official `Windows.Services.Store.StoreContext` (`GetAppLicenseAsync` → `AddOnLicenses` keyed by add-on **Store ID**; `RequestPurchaseAsync` on UI thread with owner HWND via `InitializeWithWindow`).
- Unlocks **only** when a verified active entitlement exists; purchase success alone never unlocks. Checks at startup, after purchase, on Restore, and when re-activated (returning from Store).
- Handles cancel, network/server errors, Store unavailable, unconfigured Store ID; keeps verified Premium through temporary outages.
- Premium dialog: **Remove All Ads Forever**, **€1.99 one-time**, no subscription, Purchase/Restore/Not now, in-window status messages; ads disappear immediately on verified entitlement.
- **Debug-only `DEV_TEST_MODE`** simulation panel (success, cancel, network failure, unverifiable “success”, reset) compiled out of Release — verified by Release tests.

### Privacy & GDPR
- First-run **consent dialog** before any ad loads (Allow ads / No thanks; closing = decline); enhanced EEA/UK/CH notice; choice/timestamp/region stored; can change anytime in Settings → Advertising.
- Honest privacy policy covering local processing, local storage, AdsJumbo and potential ad-partner web data, Microsoft Store purchases, network connections, rights, international transfers and placeholder contacts.
- No telemetry/analytics, no account, no image uploads, no admin rights requested.

### Packaging & Store readiness
- Self-contained single-file win-x64 publish (no .NET runtime required on user PCs).
- MSIX with manifest template (`runFullTrust` + `internetClient`), tile logos incl. `.scale-200`, licenses, config, privacy policy; signed dev MSIX built (placeholder identity `PixWright.DevPlaceholder`, dev cert).
- Store logos/art, **six 1920×1080 screenshots composed from real Release app captures**, English listing copy, keywords, release notes, full submission checklist.

---

## Third-party dependencies and licenses

All dependencies are free and permit commercial distribution. Full notices: `docs/THIRD_PARTY_LICENSES.md`.

| Component | Version | License | Use |
|---|---|---|---|
| .NET 8 runtime + WPF | 8.0.x / SDK 8.0.428 | MIT | App runtime/UI |
| SkiaSharp + SkiaSharp.NativeAssets.Win32 | 3.119.1 | MIT (NuGet) + permissive third-party notices | Image decode/encode/resize |
| Microsoft.Web.WebView2 | 1.0.4443.33 | BSD-3-Clause (package `LICENSE.txt`) | Ad container |
| xUnit / xunit.runner.visualstudio | 2.9.2 / 2.8.2 | Apache-2.0 | Tests only |
| Microsoft.NET.Test.Sdk | 17.11.1 | MIT | Tests only |
| Microsoft.Windows.SDK.BuildTools | 10.0.26100.1742 | Microsoft license (build tool) | MSIX pack/sign only |
| Pillow / uiautomation (Python) | 12.x / 2.0.29 | MIT-CMU / Apache-2.0 | QA/asset scripts only |
| AdsJumbo | web service | third-party service | Ads after consent + publisher activation |

No paid tools/libraries, no SQLite, no service signups or purchases were made while building.

---

## Build and run from source

Prerequisites on this PC: `.NET 8 SDK` at `C:\Users\matja\.dotnet8\dotnet.exe` (installed locally because no system .NET existed). On a normal dev machine, use `dotnet` from PATH.

```powershell
# Build Debug (includes DEV_TEST_MODE simulation panel)
C:\Users\matja\.dotnet8\dotnet.exe build src\PixWright\PixWright.csproj -c Debug

# Run Debug (set DOTNET_ROOT because SDK is user-local here; normally just run the exe)
$env:DOTNET_ROOT = "C:\Users\matja\.dotnet8"
src\PixWright\bin\Debug\net8.0-windows10.0.19041.0\win-x64\PixWright.exe --import samples\alpine_sunrise.jpg

# Publish self-contained Release (no .NET needed on target PC)
C:\Users\matja\.dotnet8\dotnet.exe publish src\PixWright\PixWright.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o dist\PixWright
# Use the Direct Edition config (ads + Store purchases disabled) in the published build
Copy-Item packaging\direct-edition\pixwright.config.json dist\PixWright\pixwright.config.json -Force
Remove-Item dist\PixWright\Microsoft.Web.WebView2.*.xml -ErrorAction SilentlyContinue

# Rebuild MSIX, distribution ZIPs and checksums; then verify
powershell -ExecutionPolicy Bypass -File packaging\build_msix.ps1
python tools\make_distribution.py
python tools\verify_distribution.py
```

`src\PixWright\pixwright.config.json` keeps `enabled: true` for both advertising and store so Debug/QA builds still exercise the dormant Store/ads code. The published Direct Edition uses `packaging\direct-edition\pixwright.config.json` with `advertising.enabled: false` and `store.enabled: false`.

CLI `--import <paths...>` is a real feature (also useful for “Open with”/tests). Environment overrides for QA: `PIXWRIGHT_DATA_DIR`, `PIXWRIGHT_CONFIG_PATH` (normal use needs neither).

### Tests

```powershell
# 57 Core/unit/integration tests
C:\Users\matja\.dotnet8\dotnet.exe test tests\PixWright.Tests\PixWright.Tests.csproj -c Release

# Legacy Store/ads-mode UI + loopback suites (Debug build; use when no other user activity is on the PC)
python tools\ui_smoke_test.py
python tools\ad_integration_test.py
# Self-contained Release Direct Edition test (5 steps; needs dist\PixWright published with direct config)
python tools\release_production_test.py
# Real Windows Explorer OLE drag-and-drop test (Debug build)
python tools\ole_drag_test.py

# Rebuild + verify MSIX
powershell -ExecutionPolicy Bypass -File packaging\build_msix.ps1
powershell -ExecutionPolicy Bypass -File tools\verify_msix.ps1
```

Results on the final Direct Edition tree: **Core 57/57 passed** and **Release Direct Edition 5/5 passed**. The earlier Store-mode build passed UI 16/16, ads loopback 3/3, Release 5/5 and OLE drag 1/1 (80/80 executed checks at that time). After adding the Direct Edition flags, fresh Debug UI/loopback reruns hit intermittent Windows UI Automation COM errors while the PC was in use (no app crash or `[ERROR]` log); see **`docs\TEST_REPORT.md`** for exact status.

Python QA requirements (test-only, not shipped): `pip install pillow uiautomation`. `test-artifacts\buildtools` holds the extracted Microsoft BuildTools used by `packaging\build_msix.ps1` (or pass `-MakeAppxPath`/`-SignToolPath`).

---

## Required manual publisher setup (only for the dormant Store/ads mode)

The distributed **Direct Edition** needs none of the following — it is free, has no ads and no purchases. These steps apply only if the owner ever wants to enable `advertising.enabled` / `store.enabled` (Microsoft Store distribution). No agreements were accepted, no purchases made, no Store submission performed.

1. **AdsJumbo (ads):** an AdsJumbo publisher account exists and the app **pixwright** was created with Application ID `91a29u9781mp` (already stored in `src\PixWright\pixwright.config.json`). Activation is still pending: the dashboard requires a Windows Store ID from Partner Center, then Save changes + **Request activation**, then approval. Only after approval set `"activationApproved": true` and rebuild. **AdsJumbo has no test mode — every ad shown counts as a real impression; never click your own ads.**
2. **Microsoft Partner Center (Premium + Store):** register at <https://storedeveloper.microsoft.com/> with real identity verification. Choose Individual or Company correctly — a **Company** account is required if publishing as a business/company (real legal details required). Reserve **PixWright**, copy Package Identity Name / Publisher (`CN=...`) / Publisher display name into `packaging\store-identity.json` (copy from `store-identity.example.json`).
3. **Create the durable add-on:** Product type **Durable**, lifetime **Forever**, name **PixWright Premium - Remove Ads Forever**, target price **€1.99 one-time**, no subscription. Put the generated 12-character **Store ID** into `store-identity.json` → `storeAddonProductId` (or `pixwright.config.json` → `store.productId`). Code and UI placeholders are described in `docs\MONETIZATION_GUIDE.md`.
4. **Host the privacy policy** at a public HTTPS URL, replace `support@example.com`, publisher legal entity/address placeholders in `PrivacyPolicy.html` / docs and `pixwright.config.json`; enter support + privacy URLs in Partner Center.
5. **Build + sign final MSIX** with real identity values (`packaging\build_msix.ps1 -ConfigPath packaging\store-identity.json` or defaults read from it) using a real publisher code-signing certificate per Partner Center guidance. The included MSIX is **dev-signed with a self-signed untrusted cert and placeholder identity — do not submit it as-is**.
6. **Store testing/publishing:** use Partner Center private flight/test accounts for real purchase and restore verification; do **not** publish without your explicit approval. See `docs\STORE_SUBMISSION_CHECKLIST.md` and listing copy `docs\STORE_LISTING.md`.

### Configuration placeholders

| Placeholder | Where |
|---|---|
| `activationApproved: false` (App ID `91a29u9781mp` is set) | `src\PixWright\pixwright.config.json`, `packaging\direct-edition\pixwright.config.json` |
| `YOUR_STORE_ADDON_PRODUCT_ID` | same config files |
| `YOUR_PARTNER_CENTER_PACKAGE_IDENTITY_NAME`, `CN=YOUR_PARTNER_CENTER_PUBLISHER_GUID`, `YOUR_PUBLISHER_DISPLAY_NAME`, `YOUR_STORE_ADDON_STORE_ID_12_CHARS`, `YOUR_ADSJUMBO_APP_ID`, `YOUR_SUPPORT_EMAIL` | `packaging\store-identity.example.json` → copy to `packaging\store-identity.json` |
| `support@example.com`, legal entity/address line | `pixwright.config.json`, `PrivacyPolicy.html`, `docs\PRIVACY_POLICY.md` |

---

## Current status and honest limitations

- **Published as Direct Edition via an anonymous file host (Gofile).** The owner declined Microsoft Store publication; `dist\PUBLISHED_LINKS.txt` lists the download links (portable ZIP + source ZIP) and SHA-256 checksums. Gofile's upload API accepted both files with exact sizes and matching MD5 hashes (the MD5 values match the local archives); the JS-rendered Gofile download page was not exercised end-to-end in a full browser from this machine. These are unlisted download links, not a curated store listing; they can disappear if the host removes them after inactivity.
- **Direct Edition has no ads and no purchases.** AdsJumbo activation was never approved (its dashboard requires a Windows Store ID and manual approval), and the Microsoft Store Premium add-on was never created because the Store route was dropped. The app therefore ships with `advertising.enabled: false` and `store.enabled: false`.
- **MSIX installation test on this PC failed with `0x800B0109` (root certificate not trusted)** because the dev self-signed certificate is not trusted by Windows; trust settings and Defender were intentionally not modified. The MSIX in `dist\` is a dev-signed by-product only; it is not part of the published downloads.
- **Real Microsoft Store purchase, live entitlement, and Store-environment restore were not executed** — the Store route was not pursued. Entitlement/purchase logic was tested with fake providers, the Debug mock provider, and the production placeholder path.
- **Real AdsJumbo ads were not requested or clicked** (no test mode exists and impressions are real). Protocol handling (`noad`, `loaded`, network failure, consent gating) was verified with a local loopback server before Direct Edition. The dormant ad path remains disabled in the published build.
- **No Store submission, no purchases, no revenue.** Store-framed screenshots under `assets\store\` were captured from the earlier Store-mode Release build; the Direct Edition UI simply omits the Premium button and ad slot.
- **Design limits:** English-only UI; input formats limited to JPG/JPEG/PNG/WebP/BMP; metadata is stripped from outputs; no crop/rotate editor (EXIF orientation is honored); single-file self-extract adds first-launch overhead; no update server for portable builds (Store handles updates).
- **Not a lawyer-reviewed policy:** privacy policy and Store checklist are practical, honest templates with clear placeholders; have the final policy/identity details reviewed before publication.

---

## License

PixWright application code © 2026 PixWright. Third-party components retain their respective licenses — see `docs\THIRD_PARTY_LICENSES.md` and the bundled `Licenses\` notices.
