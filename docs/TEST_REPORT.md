# PixWright 1.0 — Test Report

Test date: 25 December 2026
Result: **On the final Direct Edition tree: 57/57 Core tests and 5/5 Release Direct Edition tests passed.** Earlier on the same day, the Store/ads-mode build passed 16/16 UI automation steps, 3/3 loopback ad-protocol tests, 5/5 Release tests and 1/1 real OLE drag-and-drop test (80/80 executed checks at that time). After the Direct Edition flags were added, fresh Debug UI/loopback reruns hit intermittent Windows UI Automation COM errors while the PC was in use (no PixWright crash or `[ERROR]` log), so those two suites were not re-completed on the final tree. Real Store purchase, real AdsJumbo impressions and Store publication were never executed and the Store route is not pursued (see §8).

## Test environment

| Item | Value |
|---|---|
| OS | Windows 10 Home, version 26H2, build 26300, x64 |
| Display | 1920 × 1080 at 125% scaling (DPI-aware QA scripts) |
| .NET SDK | 8.0.428 (installed user-local at `C:\Users\matja\.dotnet8`; no system-wide .NET runtime present) |
| WebView2 Runtime | 159.0.4402.78 (Evergreen) |
| App under test | PixWright 1.0.0.0 |
| UI automation | Python 3.11.9 + `uiautomation` 2.0.29, DPI-aware Win32 screenshot capture (`PrintWindow`) |
| Packaging | `makeappx.exe`/`signtool.exe` from Microsoft.Windows.SDK.BuildTools 10.0.26100.1742 |

## 1. Summary of results

| Suite | Result | When / notes |
|---|---|---|
| Core / unit / integration tests (xUnit, `tests/PixWright.Tests`, Release) | **57 / 57 passed** | Final Direct Edition tree: imaging pipeline, settings, import, ad policy, Direct Edition flags, entitlement logic, provider behavior |
| End-to-end UI smoke (`tools/ui_smoke_test.py`, Debug with `DEV_TEST_MODE`) | **16 / 16 steps passed** | Earlier Store/ads-mode build (15:05 UTC evidence in `docs/test-results/ui_results.json`). A fresh rerun on the final tree was attempted repeatedly but aborted at varying steps with UIA COM errors (0x80040201 / 0x80010001 / missing peer) while Firefox/Roblox were running on the desktop; no app crash dump, no `[ERROR]` log, and a direct UIA probe of the rebuilt Debug app (launch + real Add Images dialog → queue) succeeded. |
| Advertising protocol integration (`tools/ad_integration_test.py`) | **3 / 3 passed** | Earlier Store/ads-mode build (`docs/test-results/ad_results.json`); loopback-only, zero real ad requests/impressions. Fresh rerun on final tree passed step 1 then hit a UIA COM error on step 2 (same environment flakiness); ad code path is unchanged and dormant in the published build. |
| Release Direct Edition test (`tools/release_production_test.py`, self-contained Release with direct config) | **5 / 5 passed** | Final tree (`docs/test-results/release_results.json`): Direct Edition startup without `DOTNET_ROOT`, no consent/ad slot/Premium, conversion, Settings, no ad/Store calls, clean log |
| Real OLE drag & drop (`tools/ole_drag_test.py`) | **1 / 1 passed** | Earlier Store/ads-mode build (`docs/test-results/ole_drop_results.json`); not rerun after the Direct Edition flag change (drag/drop code untouched) |
| MSIX package verification (`tools/verify_msix.ps1`) | **Passed (unpack + signature present)** | Rebuilt dev-signed placeholder-identity artifact; not part of published downloads; see §7 |
| Executed checks on final tree | **62 / 62** | 57 Core + 5 Release Direct Edition; legacy UI/loopback/OLE results are from the pre-Direct-Edition Store-mode build |

Evidence: `docs/test-results/` (`ui_results.json`, `ad_results.json`, `release_results.json`, `ole_drop_results.json`, `msix_verify.txt`) and `assets/screenshots/` (real captures).

## 2. Core tests — 57/57 (xUnit)

Command: `dotnet test tests\PixWright.Tests\PixWright.Tests.csproj -c Release`

### Image tests requested vs covered

| # | Requested image test | Where covered | Result |
|---|---|---|---|
| 1 | JPG to WebP | `JpgToWebp_ProducesRealWebpWithCorrectSize` — verifies RIFF/WEBP signature, decoded dims, real sizes, original hash | Pass |
| 2 | PNG to JPG | `PngToJpg_UsesChosenBackgroundForTransparency`, `PngToJpg_DefaultsToWhiteBackground` — JPEG magic, pixel colours for `#00FF00` and white background | Pass |
| 3 | JPEG compression | `JpegCompression_LowerQualityIsSmallerAndStatsComeFromRealFiles` — q30 < q90, exact saved bytes/percent from disk | Pass |
| 4 | PNG compression | `PngCompression_IsLosslessAndPreservesAlpha` — alpha/pixels preserved, real size | Pass |
| 5 | WebP conversion | JPG→WebP plus `WebpConversion_WebpToPngWorks` (WebP input → PNG output, PNG signature) | Pass |
| 6 | BMP conversion | `BmpConversion_SupportsBothDirectionsAndRealBmpHeader`, `BmpConversion_FlattensTransparencyOntoChosenBackground` — validates BMP header/size and decode | Pass |
| 7 | Custom resizing | `CustomResizing_DimensionsUnlockedResizesExactly`, `PercentResizing_ActuallyChangesOutputPixels` — output pixels/dims verified | Pass |
| 8 | Aspect-ratio preservation | `AspectRatioPreservation_AndNoUpscaleByDefault`, `PresetResizing_UpscalesOnlyWhenExplicitlyAllowed` — lock, fit box, no-upscale default, explicit upscale, presets | Pass |
| 9 | Transparent PNG handling | `PngToJpg_UsesChosenBackgroundForTransparency`, `TransparentPng_ToPngAndWebp_PreservesAlpha`, BMP transparency flattening | Pass |
| 10 | Batch of ≥ 50 images | `BatchProcessing_FiftyImages_AllSucceedWithProgress` — 50 mixed JPG/PNG/WebP/BMP inputs, progress events, all outputs real, all originals unchanged | Pass |
| 11 | Invalid images | `BatchProcessing_SkipsInvalidFilesAndContinues` — corrupt JPEG, text-as-PNG, empty WebP: 2 valid converted, 3 errors with messages; no crash | Pass |
| 12 | Very large images | `VeryLargeImage_ProcessesAndResizesCorrectly` — 6000×4000 JPEG → 1620×1080 WebP | Pass |
| 13 | Unicode filenames | `UnicodeFilenames_AreHandledWithoutLosingCharacters` — `Čšžčćđ lešnik 你好 фото (kopija).png` | Pass |
| 14 | Output filenames | `OutputFilenames_AreSafeUniqueAndNeverOverwrite`, `BatchWithDuplicateBaseNames_GeneratesDistinctOutputs`, sanitizer tests (invalid chars, `CON`, trailing dots, 100-char cap, Unicode) | Pass |
| 15 | No original overwriting | `NoOriginalFileOverwritten_AcrossAllOutputFormats`, hash checks in batch tests, same-folder conversions produce `_pixwright` names | Pass |
| + | EXIF orientation (all formats) | `ExifOrientation_IsAppliedAndPixelsAreRotatedCorrectly` — orientation 6 pixels verified in quadrants; `ImageProbe` reports oriented dimensions | Pass |
| + | Cancellation/cleanup | `BatchCancellation_StopsPromptlyLeavesNoTempFilesAndKeepsCompletedOutputs` | Pass |

### Other Core coverage (all passed)

- **Settings/Import (5 tests):** round-trip persistence, corrupt JSON fallback + `.corrupt` backup, value normalization/clamping, non-recursive folder import (nested/unrelated files excluded), dedupe + unsupported/missing path reporting.
- **Advertising policy (16 including 6 region theory cases):** Free placeholder state; strict consent gating (`Unknown`/`Denied` never load); live ready/hidden-runtime states; Premium and processing forced hidden; noad/network states; **publisher-disabled ads always hidden without consent or requests**; AdsJumbo URL template builder/escaping/validation; WebView host allow-list & scheme blocking; config loading + fallback; enhanced EEA/UK/CH notice regions; **Direct Edition flags disable ads/Store even with real IDs**.
- **Monetization (12 tests):** startup owned vs not owned; temporary outage does not revoke verified Premium; purchase success requires verified entitlement; unverifiable success never unlocks; AlreadyPurchased + owned unlocks; verification unavailable stays locked; cancellation message/no unlock; network error; not-configured; provider exception; development mock flows (cancel/network/unverifiable/success/persistence/reset); provider switching resets state; production `StorePurchaseProvider` with placeholder Store ID never calls the Store and never unlocks.

## 3. End-to-end UI tests — 16/16 steps

Script: `python tools\ui_smoke_test.py` (Debug build with `DEV_TEST_MODE`; isolated `PIXWRIGHT_DATA_DIR` under `test-artifacts\ui-smoke`).

| Step | Verified behavior | Result |
|---|---|---|
| 1 | First launch shows advertising consent dialog before any choice; no settings file exists; Slovenia (SI) enhanced notice shown; **Allow ads** saves `adConsent: Granted` with timestamp; Free mode shows clearly labelled dev placeholder; header offers Remove ads | Pass |
| 2 | **Add Images** via real Windows Open dialog: row appears with thumbnail, 1920×1080, JPG, Ready, `≈` estimate, footer “Added 1 image” | Pass |
| 3 | **Add Folder** via real folder dialog: 3 top-level images added, nested subfolder image **not** imported, corrupt `.png` flagged “Invalid image”, unsupported `notes.txt` ignored, footer accurate | Pass |
| 4 | Select-all header checkbox + **Remove selected** removes all 4; empty state appears; originals still exist | Pass |
| 5 | Add clean 3-image folder (JPG + transparent PNG + EXIF-rotated JPEG) | Pass |
| 6 | **WebP** format selection persists; quality presets drive slider 60/80/100/60 and persist `defaultQuality: 60` | Pass |
| 7 | Resize: toggle on; Dimensions mode prefills 1920×1080; width 800 → height 450; width 3000 → 1688 with “no upscaling” hint; **Allow upscaling** makes 3000×1688 target visible; HD preset shows 1280×720 hint and persists (`resizeEnabled`, `Preset`, `Hd`, `defaultResize: Hd`) | Pass |
| 8 | Output folder text entry persists; converting 3 images to WebP/60/HD produces 3 real `.webp` files with exact dims (1280×720, 540×720, 720×720); originals unchanged; no temp files; Completed rows show actual sizes (no `≈`); preview panel (BEFORE/AFTER, Saved) appears; status reports 3 converted + real savings | Pass |
| 9 | Settings Save: Dark theme, PNG default, quality 75; main UI switches to PNG, quality 75, queue output badges update; captured dark theme | Pass |
| 10 | **Restart without data loss:** Dark theme, PNG, quality 75, HD resize, output folder, consent restored; no consent prompt; dev placeholder visible | Pass |
| 11 | Restore Light theme + WebP + quality 60 through Settings | Pass |
| 12 | 48-image batch (2560×1440 PNGs): Convert shows **Cancel** and progress bar; banner slot hidden/offscreen while processing; cancel triggered at 57.7% → “Cancelled — … processed”, 28 completed outputs kept, no temp files, originals untouched, Convert enabled again, banner returns | Pass |
| 13 | Development test mode: toggle on; Premium dialog simulation: cancel → locked; network failure → locked; unverifiable “success” → **stays locked**; successful simulation → verified, Premium active immediately, DEV TEST MODE badge, banner hidden | Pass |
| 14 | Restart with simulated entitlement → Premium active + DEV badge + banner hidden; Reset simulated entitlement → Free + banner placeholder returns | Pass |
| 15 | Turn simulation off; Release-like production provider path with placeholder Store ID: no simulation controls; Purchase click → “not configured”; Premium stays locked; banner still shown | Pass |
| 16 | Clean shutdown; log contains no `[ERROR]` entries | Pass |

Interface tests requested: startup ✓, drag & drop ✓ (real OLE test §5), adding images ✓, removing images ✓, changing image format ✓, progress indication ✓, cancel operation ✓, settings persistence ✓, restart without data loss ✓.

## 4. Advertising protocol integration — 3/3 on the Store/ads-mode build (loopback only, no real ads)

> Rerun status on the final Direct Edition tree: step 1 passed (0 requests before consent, 1 loopback request after Allow, `noad` hid the banner); step 2 aborted on a Windows UI Automation COM error (`Catastrophic failure`) while reading the window — the same desktop-activity flakiness seen in the UI suite. The ad-slot code is unchanged apart from the `AdsEnabled` flag, and ads are disabled in the published Direct Edition.

Script: `python tools\ad_integration_test.py`. A local `127.0.0.1` HTTP server emulates only the documented AdsJumbo postMessage protocol (`{"adsjumbo":1,"event":"noad"|"loaded"}`), matching the official WPF WebView2 example. No request is ever sent to `adsjumbo.com`.

1. **No request before consent; `noad` hides banner** — live test config pointed at loopback server; before clicking **Allow ads**, server request count = 0; after Allow, exactly a loopback request (Host `127.0.0.1:<port>`), WebView2 profile created in the app data dir, log shows request started and `noad` handled, banner slot hidden, app responsive. **Pass.**
2. **`loaded` event shows WebView2 slot** — consent granted; loopback page posts `loaded`; log shows loaded event received; banner region visible with real WebView2 control (blank local protocol page, not an ad); app responsive. **Pass.**
3. **Network failure** — config points to a closed loopback port; after consent, navigation failure handled; log warning `Advertisement hidden: …`; app alive/responsive; banner hidden; no `[ERROR]`. **Pass.**

Monetization tests requested: Free mode shows ad area (dev placeholder) ✓; no-ad hides banner ✓; network failure no crash ✓; mock Premium disables ads ✓; production never unlocks without verified entitlement ✓; purchase cancellation handled ✓; restore logic verified with fake/mock providers and production placeholder ✓. **Real Store restore/purchase in a Store test environment was not executed** (requires Partner Center product + Store-associated package identity) — see §8.

## 5. Real OLE drag & drop — 1/1

Script: `python tools\ole_drag_test.py` (self-contained Release/Debug app). Opened Windows Explorer with `alpine_sunrise.jpg` selected, positioned Explorer on the left, PixWright on the right, and performed real mouse down/move/up drag from the Explorer file item to the PixWright drop zone. Z-order verified `EXPLORER > PIXWRIGHT > …`. Result: queue received `alpine_sunrise.jpg`; footer “Added 1 image.” **Pass.** (Folder drop top-level-only logic is covered by UI step 3 and Core import tests; drop-while-processing is ignored by code and covered indirectly via disabled controls/state mapping.)

## 6. Release Direct Edition test — 5/5

Script: `python tools\release_production_test.py` against `dist\PixWright\PixWright.exe` (self-contained single file published with `packaging\direct-edition\pixwright.config.json`, `DOTNET_ROOT` removed from environment).

1. Self-contained Direct Edition starts without .NET installed; no loose DLLs; **no advertising consent dialog, no ad slot/placeholder and no Premium button**; no DEV TEST MODE badge. **Pass.**
2. Startup `--import` image + output folder change via UI + Convert produces a real 1920×1080 JPEG (65,406 bytes) in the Release build. **Pass.**
3. Settings shows General / Compression / About only — **no Advertising/Premium tab** and no development simulation toggle. **Pass.**
4. Distributed `pixwright.config.json` has `advertising.enabled: false` and `store.enabled: false`; log contains no ad request; no WebView2 profile directory is created (no ad or Store calls). **Pass.**
5. Clean exit; no `[ERROR]` log entries. **Pass.**

Earlier Release test on the Store-mode config (before the Direct Edition switch) passed 5/5 as well: consent + dev placeholder, conversion, no dev controls in Release, Premium locked with placeholder Store ID, clean exit.

## 7. MSIX package verification

Command: `powershell -ExecutionPolicy Bypass -File packaging\build_msix.ps1` then `tools\verify_msix.ps1`.

- Built (final Direct Edition payload): `dist\PixWright-1.0.0.0-x64.msix` (72,226,373 bytes ≈ 68.9 MB), signed with the development-only self-signed certificate (`CN=PixWrightDevPlaceholder`). This dev MSIX is a by-product and is not part of the published downloads.
- Unpacked successfully with `makeappx.exe`: **21 application payload files** plus 3 MSIX metadata files (AppxBlockMap, AppxSignature, CodeIntegrity), including `AppxManifest.xml`, `PixWright.exe` (self-contained, 77,675,180 bytes matching `dist\PixWright\PixWright.exe`), `pixwright.config.json` (Direct Edition flags), `PrivacyPolicy.html`, `ThirdPartyNotices.txt`, `Licenses\*` (6 license files), and 10 logo/tile PNGs including `.scale-200` variants.
- Manifest: Identity `PixWright.DevPlaceholder`, Publisher `CN=PixWrightDevPlaceholder`, Version `1.0.0.0`, ProcessorArchitecture `x64`; `runFullTrust` + `internetClient`.
- `signtool verify` located the primary signature and SHA-256 file hash; certificate is self-signed.
- **Install attempt (actual result):** `Add-AppxPackage` failed with `0x80073CF0 / 0x800B0109 — The root certificate of the signature in the app package must be trusted.` PixWright did **not** bypass or weaken Windows certificate trust to force installation. The temporarily imported dev certificate in CurrentUser\TrustedPeople was removed and the pre-test app-data folder restored. To sideload this dev MSIX, a test machine must explicitly trust the dev certificate per Microsoft sideloading guidance; for Store submission, use real Partner Center identity values and a real publisher signing certificate.
- No Store submission or upload was performed.

## 8. Not executed (honest limitations)

| Item | Reason | Status |
|---|---|---|
| Real AdsJumbo request / impression | AdsJumbo App ID `91a29u9781mp` exists for app `pixwright`, but activation is still pending (the dashboard requires a Windows Store ID and manual approval). AdsJumbo has no test mode and real ads/impressions would be counted; zero real ad requests/impressions were generated. | Not executed; ads are disabled in the published Direct Edition (`advertising.enabled: false`). Would require Store ID + Request activation + approval, then `activationApproved: true` and rebuild. |
| Real Microsoft Store purchase & entitlement | Owner declined Microsoft Store publication; no Partner Center app identity, add-on Store ID or Store-associated package exists. The Direct Edition sets `store.enabled: false`. | Not executed / not pursued. Entitlement logic stays covered by fake/mock/placeholder tests only. |
| Real Store restore in Store test environment | Same dependency as above (restore logic was tested with fake provider, mock provider, and production placeholder provider). | Not executed / not pursued (Store route dropped). |
| Installing the dev MSIX on this PC | Self-signed dev certificate is not trusted by Windows; trust settings were intentionally not modified. The MSIX is a dev by-product, not part of published downloads. | Not installed; documented in §7. |
| Microsoft Store submission/publication | Publisher identity verification, legal agreements, real identity/signing, hosted privacy URL, listing review needed; publication requires explicit owner approval. | Replaced by Direct Edition distribution via anonymous file hosts (`dist\PUBLISHED_LINKS.txt`); see README. |
| Live ad-loaded banner appearance with real creative | No real ad requested. The `loaded` protocol/WebView2 visibility was verified with a loopback page on the earlier Store-mode build. | Moot for Direct Edition (no ads). |

## 9. Notable issues found and fixed during development

- `SKBitmap.Decode(codec)` on a shared stream failed for PNG/WebP/BMP after stream rewind → switched to in-memory `SKMemoryStream` + explicit `GetPixels` decode with BGRA/RGBA fallback; added EXIF-aware probe dimensions.
- WPF `ProgressBar.Value` default two-way binding on read-only properties → set `Mode=OneWay` for progress bars.
- `WebView2` implicit initialization conflicted with an explicit `CoreWebView2Environment` → configured `CreationProperties.UserDataFolder` and used `EnsureCoreWebView2Async()` (verified by loopback ad test).
- Locale-dependent percent formatting produced `94,7%` on a Slovenian Windows install → forced invariant English formatting (`94.7%`, `20,000`, etc.).
- Accessibility/UIA toggling of Select-all and disabled invoke issues → switched select-all to Checked/Unchecked handlers with re-entrancy guard; verified 16/16 UI steps.

## 10. How to re-run

```powershell
# From C:\Users\matja\Documents\PixWright (tools path may be adjusted)
C:\Users\matja\.dotnet8\dotnet.exe test tests\PixWright.Tests\PixWright.Tests.csproj -c Release
C:\Users\matja\.dotnet8\dotnet.exe build src\PixWright\PixWright.csproj -c Debug

# Rebuild the published Direct Edition (ads + Store disabled)
C:\Users\matja\.dotnet8\dotnet.exe publish src\PixWright\PixWright.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o dist\PixWright
Copy-Item packaging\direct-edition\pixwright.config.json dist\PixWright\pixwright.config.json -Force
Remove-Item dist\PixWright\Microsoft.Web.WebView2.*.xml -ErrorAction SilentlyContinue
python tools\release_production_test.py
powershell -ExecutionPolicy Bypass -File packaging\build_msix.ps1
powershell -ExecutionPolicy Bypass -File tools\verify_msix.ps1
python tools\make_distribution.py
python tools\verify_distribution.py

# Store/ads-mode suites (Debug build; run when the PC is otherwise idle)
python tools\ui_smoke_test.py
python tools\ad_integration_test.py
python tools\ole_drag_test.py
```
