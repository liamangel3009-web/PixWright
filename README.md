# PixWright — Pictures, handled properly.

**A small, honest Windows app that converts, compresses and resizes JPG, PNG, WebP and BMP images — entirely on your own PC. Free, offline, no ads, no account, no AI.**

[![Windows 10/11 x64](https://img.shields.io/badge/Windows-10%20%7C%2011%20x64-1e2b26?logo=windows&logoColor=f3eee4)](#download)
[![Version](https://img.shields.io/badge/version-1.0.0-c0462b)](#download)
[![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)](#build-from-source)
[![No ads · No tracking](https://img.shields.io/badge/no%20ads-no%20tracking-2f7d55)](#privacy)

[**⬇ Download the latest release**](https://github.com/liamangel3009-web/PixWright/releases/latest) · [**Website**](https://liamangel3009-web.github.io/PixWright/) · [**What it does**](#what-it-does) · [**Screenshots**](#screenshots) · [**FAQ**](#faq)

![PixWright — Pictures, handled properly.](assets/logo-wordmark.png)

![PixWright main window](assets/screenshots/direct/main_converted_light.png)

> **Why “Wright”?** A wright is a maker — a wheelwright, a cartwright, a playwright. Someone who builds one thing and builds it properly. **PixWright is a picture-wright:** a focused desktop tool for pictures on a Windows disk, built by hand with C#, WPF and .NET 8, with an original mark (a cream “W” like a mountain ridge, inside crop marks, under a vermilion sun) and no stock artwork. Most image tools want your email, your upload, a subscription, or your attention. PixWright asks for none of that.

---

## Download

Get PixWright from the **[latest GitHub Release](https://github.com/liamangel3009-web/PixWright/releases/latest)**:

| Asset | Description |
|---|---|
| `PixWright-1.0.0-win-x64-portable.zip` | **Portable app** (~68.5 MB). Extract anywhere and run `PixWright.exe`. Self-contained: no installer and no .NET runtime needed. |
| `PixWright-1.0.0-source.zip` | Complete source archive (solution, tests, build scripts, docs, website). |
| `SHA256SUMS.txt` | SHA-256 checksums for the release files. |

**System requirements:** Windows 10 (version 1809 or later) or Windows 11, 64-bit. No internet connection is needed to use PixWright.

**Run it:**
1. Download `PixWright-1.0.0-win-x64-portable.zip` from the latest release.
2. Extract the ZIP anywhere (for example `Documents\PixWright`).
3. Run `PixWright.exe`.

> PixWright is **unsigned**, so Windows SmartScreen may show a warning the first time: click **More info → Run anyway**. You can verify your download with `Get-FileHash .\PixWright-1.0.0-win-x64-portable.zip -Algorithm SHA256` and compare it with `SHA256SUMS.txt` in the release.

---

## What it does

Six things, done well:

1. **Convert** — JPG/JPEG, PNG, WebP and BMP in every direction.
2. **Compress** — a real quality slider (1–100) with honest presets: Maximum Quality (100), High Quality (90), Balanced (80), Small File (60), Maximum Compression (30). PNG stays lossless.
3. **Resize** — by width/height with aspect-ratio lock, by percentage, or with presets:
   - Email — 1280×1280
   - Website — 1920×1920
   - Social Media — 1080×1080
   - HD — 1280×720
   - Full HD — 1920×1080
   - 4K — 3840×2160
   - It never enlarges a picture unless you explicitly allow it.
4. **Batch** — add many images, drag & drop files or folders (top level only — never recursive), watch per-file and overall progress, skip invalid files with clear messages, cancel safely at any time.
5. **Keep originals safe** — original files are never modified, moved or overwritten. Outputs get careful unique names (`photo_pixwright.webp`, `photo_pixwright (2).webp`, …) and are written atomically.
6. **Stay private** — every pixel is processed on your PC. No network requests, no ads, no telemetry, no account.

Other details that matter:

- **Transparency handled:** PNG and WebP keep alpha; JPG and BMP are flattened onto white or a custom background colour.
- **Honest sizes:** before conversion, estimates are clearly marked `≈`; after conversion, real dimensions, bytes and percentage saved are read from the actual output files.
- **EXIF orientation** is applied to the pixels; metadata is stripped from outputs.
- **Light and Dark themes** — warm paper in daylight, soft ink at night — both designed, not inverted.
- **Settings:** theme, output folder, default format, default quality, default resize behaviour, aspect-ratio default, upscaling default.

### Supported conversions

| From | To |
|---|---|
| JPG / JPEG | JPG, PNG, WebP, BMP |
| PNG | JPG, PNG, WebP, BMP |
| WebP | JPG, PNG, WebP, BMP |
| BMP | JPG, PNG, WebP, BMP |

---

## Screenshots

| A queue ready to go | Converted, with real before/after sizes |
|---|---|
| ![Queue](assets/screenshots/direct/main_queue_light.png) | ![Converted](assets/screenshots/direct/main_converted_light.png) |

| Dark theme | Settings |
|---|---|
| ![Dark theme](assets/screenshots/direct/main_dark.png) | ![Settings](assets/screenshots/direct/settings_about.png) |

More screenshots are on the [website](https://liamangel3009-web.github.io/PixWright/#screenshots).

---

## How to use

1. **Add images** — drag & drop files or a folder onto the window, or click **Add Images** / **Add Folder**. Supported inputs: JPG, PNG, WebP, BMP.
2. **Choose output settings** — output format, quality slider or preset, optional resizing, output folder, and a background colour for JPG/BMP.
3. **Convert** — press **Convert N images**. Watch per-file and overall progress; cancel safely at any time.
4. **Review results** — select a completed image to see the real **BEFORE / AFTER** preview, dimensions and exact bytes/percentage saved. Open the file or its folder from the preview panel.

Original files are never deleted, moved or modified. Output files get automatic collision-free names.

---

## Privacy

- **100% local processing** — decoding, resizing, flattening and encoding happen on your PC.
- **No network requests** in the Direct Edition — no ads, no telemetry, no analytics, no crash reporting, no update pings.
- **No account required.**
- Settings and logs are stored locally in `%LOCALAPPDATA%\PixWright`.
- See the [privacy policy](site/privacy.html) (also bundled in the app). The AdsJumbo / Microsoft Store sections describe the dormant Store-build path only and are not active here.

---

## FAQ

**Is PixWright really free?**
Yes. Every image tool is included free, with no ads, no purchases and no account. There is no paid tier.

**Does PixWright upload my images?**
No. Everything is processed locally and the app makes no network connections.

**Can I convert JPG to WebP, PNG to JPG, or WebP to PNG in bulk?**
Yes. Add any number of images, pick the output format once, and convert the whole queue.

**Does it resize images without stretching them?**
Yes. Keep “Preserve aspect ratio” enabled and images are fitted inside the target size without cropping. Upscaling is off by default.

**What happens to transparency when converting PNG to JPG?**
Transparent pixels are flattened onto white, or a custom hex colour you choose.

**Will my originals be overwritten?**
Never. PixWright writes new files with safe unique names and never overwrites existing files.

**Why does Windows SmartScreen warn me?**
The portable executable is not code-signed. Click **More info → Run anyway**, or verify the SHA-256 checksum first.

**What is PixWright not?**
Not an online service, not a photo editor (no crop, filters or layers), not an AI tool, not code-signed yet, and English-only in v1.0.0.

**Is the source code available?**
Yes — this repository contains the full C#/.NET 8 source, unit tests, QA scripts, build scripts and website source. See [Build from source](#build-from-source).

---

## Build from source

Requirements: [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) on Windows x64.

```powershell
# Run the unit tests (57 tests)
dotnet test tests\PixWright.Tests\PixWright.Tests.csproj -c Release

# Build and run the Debug app
dotnet build src\PixWright\PixWright.csproj -c Debug

# Publish the self-contained Direct Edition
dotnet publish src\PixWright\PixWright.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o dist\PixWright
Copy-Item packaging\direct-edition\pixwright.config.json dist\PixWright\pixwright.config.json -Force
Remove-Item dist\PixWright\Microsoft.Web.WebView2.*.xml -ErrorAction SilentlyContinue
```

Project layout:

```
PixWright/
├─ src/
│  ├─ PixWright.Core/     # Imaging pipeline (SkiaSharp), resize/format models, settings, import, optional ads/Store logic
│  └─ PixWright/          # WPF .NET 8 app (themes, windows, view models, services)
├─ tests/PixWright.Tests/ # xUnit tests (57 tests)
├─ tools/                 # QA automation, screenshot capture, asset and release scripts
├─ packaging/             # Direct Edition config, MSIX template/build scripts
├─ site/                  # GitHub Pages website source
├─ assets/                # Original marks, wordmark, screenshots
├─ docs/                  # User manual, privacy policy, architecture, test report, project report
└─ samples/               # Sample images used by tests and screenshots
```

Technical details: SkiaSharp 3.119.1 for decode/encode/resize; custom 24-bit BMP writer; EXIF orientation via `SKCodec.EncodedOrigin`; atomic output writes; WPF with MVVM-style bindings; single-file self-contained publish for `win-x64`. The original mark, wordmark and tiles are generated procedurally in `tools/generate_assets.py`.

### Tests and QA

- **57/57** Core/unit/integration tests pass (imaging pipeline, formats, resize math, EXIF, transparency, batch, cancellation, filename safety, settings, import, ad policy, entitlement logic).
- **5/5** Release Direct Edition UI checks pass on the self-contained build (launch without .NET, no consent/ad/Premium UI, real image conversion, Settings, no ad/Store calls, clean log).
- See [`docs/TEST_REPORT.md`](docs/TEST_REPORT.md) for full results, evidence, and the list of checks that were **not** executed (real Store purchases, real ad impressions).
- Full delivery/engineering report: [`docs/PROJECT_REPORT.md`](docs/PROJECT_REPORT.md).

---

## Project status and honest limitations

- **This is the Direct Edition (v1.0.0):** free, no advertising, no purchases. The earlier Microsoft Store / Premium / AdsJumbo code path is dormant and not active; no Store submission was made.
- **Distribution:** GitHub Releases (this repository) plus the [GitHub Pages website](https://liamangel3009-web.github.io/PixWright/). The portable ZIP is unsigned; SmartScreen may warn.
- **No auto-updates:** check the Releases page for new versions and replace the application files (settings and images are untouched).
- **Design limits:** English-only UI; input formats limited to JPG/JPEG/PNG/WebP/BMP; metadata is stripped from outputs; no crop/rotate editor (EXIF orientation is honoured); single-file self-extract adds first-launch overhead.
- **No license file:** PixWright application code © 2026 PixWright. Third-party components keep their own licenses — see [`docs/THIRD_PARTY_LICENSES.md`](docs/THIRD_PARTY_LICENSES.md) and the bundled `Licenses/` notices.
- The privacy policy contact still uses the `support@example.com` placeholder and is not lawyer-reviewed.

---

## Third-party components

| Component | License | Use |
|---|---|---|
| .NET 8 runtime + WPF | MIT | Runtime / UI |
| SkiaSharp + SkiaSharp.NativeAssets.Win32 3.119.1 | MIT | Image decode / encode / resize |
| Microsoft.Web.WebView2 1.0.4443.33 | BSD-3-Clause | Only used by the dormant ad path; inactive in the Direct Edition |
| xUnit, Microsoft.NET.Test.Sdk | Apache-2.0 / MIT | Tests only |
| Pillow, uiautomation (Python) | MIT-CMU / Apache-2.0 | QA scripts only (not shipped) |

Full notices: [`docs/THIRD_PARTY_LICENSES.md`](docs/THIRD_PARTY_LICENSES.md).
