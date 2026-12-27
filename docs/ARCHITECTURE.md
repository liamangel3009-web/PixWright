# PixWright 1.0 — Architecture & Engineering Notes

## Solution layout

```
PixWright/
├─ PixWright.sln
├─ src/
│  ├─ PixWright.Core/            .NET 8 class library (net8.0-windows10.0.19041.0)
│  │  ├─ Models/                formats, resize presets/calculator, AppSettings
│  │  ├─ Imaging/               SkiaSharp decode/orient/resize/encode pipeline, BMP writer,
│  │  │                         batch processor, output path resolver, probe, thumbnails, size estimator
│  │  ├─ Services/              settings JSON, import expansion, AppConfig, logs
│  │  ├─ Advertising/           AdPolicy (pure state machine), AdUrlBuilder, PrivacyRegions
│  │  └─ Monetization/          EntitlementService, IStorePurchaseProvider, StorePurchaseProvider,
│  │                            DevelopmentMockStoreProvider (Debug-only usage)
│  └─ PixWright/                 WPF .NET 8 application (x64, self-contained publish)
│     ├─ Themes/                Light.xaml / Dark.xaml dynamic palettes + Styles.xaml
│     ├─ ViewModels/            MainViewModel, QueueItemViewModel, SettingsDraft
│     ├─ Services/              AppServices (composition root), AdvertisingService (WebView2), ShellHelper
│     ├─ Windows/               SettingsWindow, PremiumWindow, ConsentWindow, ColorPickerWindow, AppDialog
│     ├─ Converters/            XAML value converters
│     ├─ Assets/                logo.png / logo.ico
│     ├─ Licenses/              bundled third-party license texts
│     ├─ pixwright.config.json   AdsJumbo + Microsoft Store + contact placeholders
│     ├─ PrivacyPolicy.html     in-app privacy policy
│     └─ ThirdPartyNotices.txt
├─ tests/PixWright.Tests/        xUnit test suite (57 tests)
├─ tools/                       QA automation, asset/sample generators, screenshot capture/compose
├─ packaging/                   AppxManifest template, Store assets, build scripts, dev cert tooling
├─ assets/                      brand icon, wordmark, Store art, screenshots
├─ docs/                        user manual, policies, licenses, listing copy, guides, test report
└─ dist/                        Release app folder, MSIX, portable ZIP
```

## Distribution modes

- **Direct Edition (published build):** `packaging\direct-edition\pixwright.config.json` sets `advertising.enabled: false` and `store.enabled: false`. `AdPolicy` returns `HiddenPublisherDisabled` before any consent/load logic, so `AdvertisingService` never initializes WebView2 or starts an ad session; `MainWindow` skips the first-run consent dialog and Store entitlement checks and hides the Premium button; `SettingsWindow` hides the Advertising tab, consent/Premium buttons and adjusts the About copyright/update text. Image processing is identical to Store mode.
- **Store/ads mode (dormant):** `src\PixWright\pixwright.config.json` keeps both flags `true` so Debug/QA builds can exercise consent, AdsJumbo WebView2 loading (loopback/localhost test template), and the Premium simulation/production-code paths.

## Image pipeline (Core)

- **Decode:** `SkiaImageLoader` reads the file into memory (never locking the source), uses `SKCodec` with strict format validation (JPG/PNG/WebP/BMP only), decodes to BGRA8888 with alpha handling, and applies EXIF orientation (all 8 orientations) with exact integer transforms. Display dimensions after orientation are used throughout (queue, result, resize planning).
- **Resize:** `ResizeCalculator` computes targets for Dimensions (locked = fit within box, unlocked = exact), Percentage, and Preset (bounding box). Upscaling is clamped to original size unless `AllowUpscaling` is explicitly true. Max side is 20,000 px.
- **Alpha flattening:** outputs without transparency (JPG/BMP) are composited over an opaque background (`#RRGGBB`, default white).
- **Encode:** SkiaSharp encodes JPG, PNG, WebP (quality 1–100; PNG lossless). BMP output is written by a custom 24-bit bottom-up BMP writer reading Skia pixels. Output is written to a uniquely named `.pixwright-*.tmp` file and atomically moved; existing files are never overwritten.
- **Output names:** `OutputPathResolver` sanitizes stems (invalid chars, trailing dots/spaces, reserved device names, 100-char cap), preserves Unicode, avoids the input path, and resolves collisions with `_pixwright` / ` (2)` numbering. Batch reserves names in a case-insensitive set.
- **Batch:** `BatchImageProcessor` processes sequentially on a background task, reports per-item and overall progress, catches per-file errors to skip invalid/corrupt files, supports cooperative cancellation between steps, and returns a `BatchSummary` with real byte totals. Temporary files are always cleaned.
- **Thumbnails/previews:** generated off the UI thread; 144 px thumbnails at import, 440 px previews lazily for the selected completed item.
- **Estimates:** `SizeEstimator` gives clearly marked `≈` estimates before processing; after conversion the real `FileInfo.Length` is used. Savings percentages are computed from real bytes (never clamped or invented).

## UI architecture (WPF)

- **MainWindow:** header, scrollable Output Settings card, drop zone, virtualized queue list, before/after preview panel, footer progress/actions, and a responsive 96 DIP banner host. MVVM-style bindings to `MainViewModel`/`QueueItemViewModel`; code-behind handles dialogs, drag/drop, OLE and view-specific behavior.
- **Theming:** `Themes/Light.xaml` and `Dark.xaml` hold dynamic brushes/effects; `App.ApplyTheme` swaps the first merged dictionary; all styles use `DynamicResource`. Title bars get dark mode via `DwmSetWindowAttribute(DWMWA_USE_IMMERSIVE_DARK_MODE)`.
- **Accessibility:** labeled buttons/inputs, `AutomationProperties.Name`/`AutomationId` on key controls for UI automation, keyboard-focusable controls with custom focus feedback.
- **Responsiveness:** image decoding/encoding runs in `Task.Run`; UI thread only updates bound properties. Add-folder/add-file probing uses a 4-permit semaphore. Adding/removing/clearing is disabled while a batch runs, keeping queue indices stable for progress mapping.
- **Drag-and-drop:** window-level `AllowDrop`, `DragEnter/DragOver/DragLeave/Drop`; dropped files/folders flow through `ImportService` (top-level folder scan, reparse points skipped). Real OLE drag from Explorer is covered by `tools/ole_drag_test.py`.

## Advertising architecture

- `AdPolicy.Evaluate` is a pure function of premium/processing/consent/live-config/runtime; states: `HiddenPremium`, `HiddenProcessing`, `NeedsConsent`, `ConsentDeclined`, `DevelopmentPlaceholder`, `ReadyToLoad`, `HiddenRuntimeMissing`, `Loaded`, `HiddenNoAd`, `HiddenNetworkUnavailable`.
- `AdvertisingService` wraps a single `WebView2`:
  - Dedicated user data folder via `CreationProperties` (avoids conflicting environment initialization).
  - Loads `AdUrlBuilder.Build(config)` only when policy says `ReadyToLoad`; attaches handlers once; reads AdsJumbo `loaded`/`noad` messages (stringified JSON or JSON object) and validates `e.Source` against allowed hosts.
  - `NewWindowRequested`/external `NavigationStarting` → default browser for HTTP(S) only; other schemes blocked.
  - 20 s hide timeout; 60 s refresh while loaded + window active; clears to `about:blank` when hidden (premium, processing, consent withdrawn, noad, network failure) so no background ad activity continues.
  - `noad`, navigation failure, timeout, WebView2 runtime missing, and exceptions all hide the slot; the app never crashes or blocks image tools.
- **Consent:** first-run modal `ConsentWindow` (Allow / No thanks; closing = denied). Stored with UTC timestamp + Windows region code. Enhanced notice for EEA/UK/CH. Settings → Advertising can change consent at any time; `AdvertisingService` listens to settings/entitlement changes.
- **Environment behavior:** without internet/WebView2 runtime, ads are hidden; image processing unaffected.

## Monetization architecture

- `IStorePurchaseProvider` abstracts the Store; production `StorePurchaseProvider`:
  - Product ID placeholder validation (`^[A-Za-z0-9]{12}$` via StoreConfig.IsConfigured) before any Store call.
  - `StoreContext.GetDefault()` initialized with main window HWND using `WinRT.Interop.InitializeWithWindow` (per Microsoft docs for desktop apps).
  - `CheckEntitlementAsync`: `GetAppLicenseAsync()` → `AddOnLicenses` (keys are add-on SKU **Store IDs** per Microsoft docs); requires `IsActive`; matches key or `InAppOfferToken` fallback.
  - `PurchaseAsync`: `RequestPurchaseAsync(storeId)` on the UI thread (EntitlementService preserves the WPF SynchronizationContext); maps StorePurchaseStatus to result statuses; the UI purchase dialog is owned by the main window.
- `EntitlementService`:
  - **Only** `CheckEntitlementAsync → Owned` sets `IsPremium=true`.
  - After a successful/already-purchased result, it re-checks entitlement; unverified success keeps Premium locked.
  - Startup, Restore, post-purchase, and window re-activation (when Store configured) checks; temporary Store outages do not revoke previously verified Premium; explicit NotOwned revokes.
  - `DevelopmentMockStoreProvider` (simulation) is selected in Debug builds only when the user enables the dev toggle; Release never references it as a provider (`#if DEV_TEST_MODE`), verified by Release UI tests.
- **Premium dialog:** price from config, benefits, purchase/restore/close, in-window status messages, no fake success; clearly marked amber simulation panel only in Debug simulation mode.

## Settings & persistence

- JSON at `%LOCALAPPDATA%\PixWright\settings.json` (camelCase, enum strings, indented). Atomic write (temp + move) with debounced saves (350 ms) and flush on exit.
- Corrupt settings are backed up (`.corrupt`) and defaults are used. Values normalized/clamped on load/save (quality 1–100, valid hex, dimensions, percent, output folder default `Pictures\PixWright Output`).
- `PIXWRIGHT_DATA_DIR` (testing/portable data separation) and `PIXWRIGHT_CONFIG_PATH` (alternate config) environment overrides exist for QA; normal users need none.
- Settings window uses a draft clone; Save maps UI choices to `AppSettings` and replaces/persists; consent and development simulation toggle save immediately by design.

## Packaging & distribution

- **Release publish:** self-contained single-file win-x64 (`PublishSingleFile`, native libs self-extract, compression). Output: `PixWright.exe` (~78 MB) + `pixwright.config.json`, `PrivacyPolicy.html`, `ThirdPartyNotices.txt`, `Licenses/`.
- **MSIX:** `packaging/AppxManifest.template.xml` + `packaging/build_msix.ps1` stage payload, copy tile assets (with `.scale-200` variants), patch IDs from optional `store-identity.json`, run `makeappx.exe pack`, and sign with `signtool.exe` (dev cert by default; real publisher cert for Store). Manifest requires `runFullTrust` (full-trust WPF) + `internetClient`.
- **Portable ZIP:** zipped `dist/PixWright` folder.
- **Source:** complete solution under `src/`, `tests/`, `tools/`, `packaging/`, `docs/`.

## Security & file-safety properties

- No admin manifest (`asInvoker`), no Defender modifications/exclusions, no downloaded executable execution, no credential reads.
- Images never uploaded; ad provider receives only banner size/App ID request via WebView2.
- WebView2 hardened settings (no DevTools/context menu/accelerators/status bar/autofill/zoom), dedicated profile, navigation host allow-list, source-origin validation for ad messages, HTTP(S)-only external links via shell.
- Output path protection: never equals input; existing files avoided; unique batch names; temp file atomic rename; `OutputPathResolver` tested with duplicates, Unicode, reserved names and existing files.
- Import scan restrictions: top-level only by default, reparse points and system files skipped, no unrelated folders.

## Known limitations / future improvements

- Store add-on and AdsJumbo App ID are placeholders until publisher setup; no real purchase/ad impression has been made by the developer.
- Real Store purchase flow and packaged MSIX activation require Partner Center association and real identity/signing; not executed locally.
- English UI only in 1.0; no PDF/HEIC/GIF/TIFF input (explicitly out of scope); metadata (EXIF/GPS/ICC) is not copied to outputs (privacy-friendly, documented); no crop/rotate editing beyond EXIF orientation.
- Single-file self-extract adds first-launch startup overhead and extracts native libraries to a per-user temp folder.
- No automatic update service for portable builds (Store handles updates for Store installs).
