# PixWright 1.0.0 — Pictures, handled properly.

Release date: 27 December 2026
Edition: **Direct Edition — free, no ads, no purchases, portable Windows x64 build**

**Downloads:** [GitHub Releases](https://github.com/liamangel3009-web/PixWright/releases/latest) · **Website:** [liamangel3009-web.github.io/PixWright](https://liamangel3009-web.github.io/PixWright/) · **Source:** [github.com/liamangel3009-web/PixWright](https://github.com/liamangel3009-web/PixWright)

| Asset | Size | SHA-256 |
|---|---|---|
| `PixWright-1.0.0-win-x64-portable.zip` | ~68.5 MB | see `SHA256SUMS.txt` |
| `PixWright-1.0.0-source.zip` | ~11–12 MB | see `SHA256SUMS.txt` |
| `SHA256SUMS.txt` | ~200 bytes | — |

Verify with `Get-FileHash .\PixWright-1.0.0-win-x64-portable.zip -Algorithm SHA256` and compare against `SHA256SUMS.txt` from the release.

## First public release under the PixWright identity

This is the first release of the app under its own name, **PixWright**, with a completely original identity instead of a generic “quick” name:

- **Original mark and icon** — a cream “W” shaped like a mountain ridge inside picture-frame crop marks, under a vermilion sun, on a deep spruce tile. Drawn procedurally in `tools/generate_assets.py`; no stock icons or generated artwork.
- **Warm editorial design** — paper, ink and vermilion palette in the Light theme; soft ink and terracotta in the Dark theme; Georgia serif display headings. Designed to feel like a crafted desktop tool, not a purple web template.
- **New website** at [liamangel3009-web.github.io/PixWright](https://liamangel3009-web.github.io/PixWright/) with the story behind the name, real screenshots, plain-spoken FAQ and honest “what it is / what it isn’t” notes.
- **New GitHub home** at [github.com/liamangel3009-web/PixWright](https://github.com/liamangel3009-web/PixWright) with the public README, screenshots and source archive.

## Highlights

- **Real image conversion** between JPG, JPEG, PNG, WebP and BMP (all directions), with EXIF orientation applied.
- **Compression** with a 1–100 quality slider and Maximum Quality / High Quality / Balanced / Small File / Maximum Compression presets. PNG is lossless; JPG/WebP use the quality value.
- **Resizing** by exact pixels (aspect-ratio lock, optional upscaling), percentage, and Email / Website / Social Media / HD / Full HD / 4K presets. No upscaling by default.
- **Transparency** preserved in PNG/WebP; flattened onto white or a custom colour for JPG/BMP.
- **Batch processing** with per-file and overall progress, cancel, skip-invalid handling, clear errors, responsive UI.
- **Safe outputs** with automatic collision-free names; originals are never overwritten or deleted.
- **Before/after preview** with real resulting dimensions, actual output sizes, bytes saved and compression percentage.
- **Drag and drop** files or folders; Add Images / Add Folder (top-level only) / Remove / Clear.
- **Direct Edition:** advertising and Microsoft Store purchases are disabled (`advertising.enabled: false`, `store.enabled: false` in `packaging/direct-edition/pixwright.config.json`). On first launch there is no consent dialog, no ad slot/placeholder, no Premium button and no Store calls; all image tools are free. Settings shows General, Compression and About only.
- **Privacy-first:** 100% local processing, no uploads, no telemetry, no network requests in the Direct Edition.
- **Dormant Store/ads mode retained in code:** the consent-gated AdsJumbo WebView2 banner and the Microsoft Store durable-add-on flow remain behind `enabled` flags for a possible future Store build; they are off in the published edition. No real ad impressions, purchases, revenue or Store submission occurred.

## Fixes and QA

- **57 Core/unit/integration tests passed** (imaging pipeline, formats, resize math, EXIF, transparency, batch, cancellation, filename safety, settings, import, ad policy, Direct Edition flags, entitlement logic).
- **5/5 Release Direct Edition tests passed** on the self-contained build: startup without .NET, no consent prompt/ad slot/Premium button, real 1920×1080 JPEG conversion, Direct Edition Settings, no ad/Store calls, clean shutdown.
- Earlier Store-mode QA (before the Direct Edition flags) passed 16 UI automation steps, 3 loopback ad-protocol tests, 5 Release tests and a real OLE drag-and-drop test. See `docs/TEST_REPORT.md` for exact status and evidence.

## Known limitations in 1.0.0

- **No ads, no Premium purchases.** The Microsoft Store route was not pursued; AdsJumbo activation requires a Windows Store ID and manual approval, and no payment provider is configured for direct sales.
- **Distribution is via GitHub Releases** plus the **GitHub Pages** website. The portable ZIP is self-contained and **unsigned**, so Windows SmartScreen may warn on first launch. There is no auto-update mechanism — check the Releases page for new versions.
- English-only interface; inputs limited to JPG/JPEG/PNG/WebP/BMP; output metadata is stripped; no update server.
- The `dist/` MSIX is a dev-signed by-product with an untrusted self-signed test certificate and is not part of the published downloads.
- Privacy policy/support details still contain the `support@example.com` placeholder; not lawyer-reviewed.
