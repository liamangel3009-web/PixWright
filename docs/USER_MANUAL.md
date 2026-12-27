# PixWright 1.0 — User Manual

**PixWright — Image Converter & Compressor**
Free to download. Convert, compress and resize JPG, JPEG, PNG, WebP and BMP images locally on your Windows PC.

> **Direct Edition (published build):** PixWright ships as a free **Direct Edition** with no advertising and no purchases. The first-launch consent dialog, ad banner, **Remove ads** button and Settings → Advertising tab described below exist only in the dormant Store/ads-mode build and are absent from the Direct Edition. Every image feature works fully in both.

---

## 1. Getting started

### Ways to run PixWright

| Package | How to run | Requirements |
|---|---|---|
| **Portable ZIP** (`dist/PixWright-1.0.0-win-x64-portable.zip`, published Direct Edition) | Extract anywhere, run `PixWright.exe` | Windows 10 version 1809 (build 17763) or later, x64. No .NET installation needed. No WebView2, ads or purchases are used in the Direct Edition. |
| **MSIX package** (`dist/PixWright-1.0.0.0-x64.msix`) | Development by-product only; not published | Windows 10 1809+ x64. Signed with an untrusted test certificate; see section 9. |
| **Microsoft Store** | Not pursued — the owner declined Store publication | — |

### First launch: advertising consent

On first launch PixWright asks for your advertising choice **before loading anything**:

- **Allow ads** — the Free version may show one small horizontal banner (728×90) at the bottom of the main window once live advertising is configured. In the current pre-release build a clearly labelled **DEVELOPMENT PLACEHOLDER** is shown instead; no ad requests are sent.
- **No thanks** — no ads are loaded and the banner slot stays hidden. **All image tools remain fully available.**

You can change your choice at any time under **Settings → Advertising**. Closing the consent dialog without choosing counts as “No thanks”.

---

## 2. The main window at a glance

- **Header:** PixWright logo, privacy badge (“100% local processing — your images never leave this PC”), **Remove ads · €1.99** (Premium) and **Settings**.
- **Output settings (left card):** output format, quality, resizing, output folder, JPG/BMP background colour, and **Reset**.
- **Drop zone (top right):** “Drop your images here” with **Add Images** and **Add Folder** buttons.
- **Queue (right card):** your images with thumbnail, name, original type, dimensions, estimated/real size, selected output format, status, and per-row remove button. Toolbar: **Remove selected**, **Clear queue**. Footer: overall progress bar, status line, **Cancel**, **Convert N images**.
- **Before/After preview panel:** appears below the queue when you select a completed image.
- **Banner slot (bottom):** one restrained ad area in Free mode only; hidden for Premium, while converting, or when no ad is available.

---

## 3. Adding images

PixWright accepts **JPG, JPEG, PNG, WebP and BMP** input.

### Add Images
Click **Add Images**, select one or more supported images, and click Open. Invalid or corrupt files are still listed with a clear **Invalid image** status and are skipped during conversion.

### Add Folder
Click **Add Folder** and choose a folder. PixWright adds **only supported images in that folder’s top level** — it never recursively scans subfolders or unrelated locations. Files with unsupported extensions (for example `.txt`, `.svg`) are ignored. Corrupt images with an image extension are flagged **Invalid image**.

### Drag and drop
Drop image files **or a folder** anywhere on the PixWright window (or onto the drop zone). The drop zone highlights while dragging. Folders are scanned top-level only, matching Add Folder. Dropping while a conversion is running is ignored until it finishes.

### Queue details
- **Selection:** click a row, Ctrl/click, Shift/click, use row checkboxes, or the header checkbox to select all. Selected rows are used by **Remove selected**.
- **Remove a single image:** click the **×** at the right of its row. Removing from the queue never deletes any file.
- **Clear queue:** asks for confirmation, then empties the queue. Original files and already converted outputs are untouched.
- **Estimated size:** shown as `≈ 412 KB`. It is a heuristic estimate based on image dimensions, output format, quality and resize. After conversion it is replaced by the **actual output file size** measured from disk.

---

## 4. Output settings

### Output format
Choose **JPG, PNG, WebP or BMP** for all queued images. Supported conversions include PNG → JPG, JPG → WebP, WebP → PNG, BMP → JPG and any supported input to any supported output.

- **JPG** — small, universal photos; no transparency.
- **PNG** — lossless, preserves transparency; the quality slider does not reduce PNG detail.
- **WebP** — modern format with small files; preserves transparency.
- **BMP** — uncompressed 24-bit bitmap, large files.

PixWright decodes real files and encodes real outputs; it never renames files or fakes conversions. EXIF orientation is applied to the pixels so rotated camera photos keep their intended orientation. Metadata (EXIF/GPS) is not copied into outputs — this protects privacy and avoids stale rotation tags.

### Quality (1–100)
Drag the slider or click a preset:
- **Maximum Quality** — 100
- **High Quality** — 90
- **Balanced** — 80
- **Small File** — 60
- **Maximum Compression** — 30

Lower quality produces smaller JPG and WebP files. PNG is lossless.

### Resize
Turn the **Resize** switch on, then choose a mode:

- **Dimensions** — enter width and/or height in pixels. With **Lock aspect ratio** enabled (default), editing one dimension updates the other based on the first valid image in the queue. With the lock off, the exact width and height are applied (possibly changing proportions). At least one value is required.
- **Percentage** — enter a scale from 1 to 1000%. For example `50` halves width and height.
- **Preset** — **Email** (fits 1280×1280), **Website** (1920×1920), **Social Media** (1080×1080), **HD** (1280×720), **Full HD** (1920×1080), **4K** (3840×2160). Presets fit the image inside the box while preserving aspect ratio; they do not crop.

**Upscaling guard:** PixWright never enlarges an image unless **Allow upscaling (larger than original)** is explicitly checked. Oversized requests keep the original dimensions.

The hint below the controls previews the target for the first valid image, e.g. `1920 × 1080 → 1280 × 720`.

### Output folder
Converted files go to the chosen folder (default: `Pictures\PixWright Output`). Use **Change folder…** or edit the path directly; **Open folder** opens it in File Explorer.

**File safety:**
- Original files are **never** overwritten, moved or deleted — even when the output folder is the same folder as the input.
- Name clashes are resolved automatically: PixWright adds `_pixwright`, then `_pixwright (2)`, `_pixwright (3)`, … (or increments ` (2)`, ` (3)` after a `_pixwright` stem) and never overwrites an existing file.
- Files are written to a temporary `.pixwright-*.tmp` file and atomically renamed after a successful encode; incomplete temp files are removed.
- Unicode names (for example `Čšž poletni lešnik 你好.jpg`) are supported. Invalid filename characters are replaced with `_`; reserved Windows device names (CON, NUL, …) are prefixed with `_`.
- Names are capped at 100 characters for the base stem.

### JPG & BMP background
JPG and 24-bit BMP do not support transparency. When converting transparent images to JPG/BMP, transparent areas are filled with the selected colour (white by default). Click the colour button to pick a preset swatch or type a custom `#RRGGBB` value. PNG and WebP keep transparency.

### Reset
**Reset** restores recommended output settings (JPG, quality 80, resizing off, default output folder, white background). It does not clear the queue or touch files.

---

## 5. Converting, progress and cancelling

1. Check your settings and the output folder.
2. Click **Convert N images** (or **Convert image** for one).
3. The queue updates per file: **Converting 42%** with a mini progress bar, then **Completed** with the real output file size, or **Failed** with a clear error (hover the status to read it). Invalid images are skipped with a message.
4. The overall progress bar in the footer shows batch progress. The status line names the current file. The UI stays responsive throughout because processing runs on background workers.
5. **Cancel** stops after the current image step. Already completed outputs are kept; remaining images are marked **Cancelled**. Temporary files are cleaned up.
6. When finished, the first completed image is selected automatically, showing the **Before/After** preview.

### Before/After preview
For a selected completed image the preview panel shows:
- **BEFORE:** format, original dimensions, original file size, thumbnail of the original.
- **AFTER:** output format, resulting dimensions, **actual** output file size, thumbnail of the real output file.
- **Saved amount and percentage** computed from real file bytes (or a clear “Size increased” message when the output is larger, e.g. PNG → BMP).
- Output format, quality used, output file name, plus **Open file** and **Show in folder**.

Click **Convert** again to re-run with new settings; new outputs are safely numbered so previous files are never overwritten.

### Errors and skipping
- Corrupt/empty files, unsupported content, unreadable files and output-folder write failures produce clear messages; one bad file never stops the batch.
- If every file fails, PixWright reports how many were skipped and keeps originals untouched.
- Closing the window during conversion asks for confirmation, cancels the remaining work, keeps completed files and exits when cleanup finishes.

---

## 6. Settings

Open **Settings** from the header. Settings are stored in `%LOCALAPPDATA%\PixWright\settings.json`; changes are saved with **Save settings** (consent and development-test-mode changes apply immediately).

### General
- **Language:** English (United States). Additional languages are planned.
- **Theme:** **Light** or **Dark** (including a dark window title bar where Windows supports it).
- **Output folder:** same folder used by the dashboard.
- **Default image format:** JPG / PNG / WebP / BMP — updates the main screen immediately on save.

### Compression
- **Default quality** (1–100) — updates the main quality slider.
- **Default resize behavior:** Original size, HD, Full HD, 4K, or **Custom (keep main-screen settings)**. Choosing HD/Full HD/4K enables Preset resizing on the main screen; Original disables resizing; Custom keeps whatever resize mode is configured on the dashboard.
- **Preserve aspect ratio by default** and **Allow upscaling images when a larger size is requested** (off by default).

### Advertising
- **Advertising status:** explains whether live ads are configured, whether live ads are enabled, whether ads are off, or whether Premium is active. In this pre-release build without an approved AdsJumbo App ID it shows **Development placeholder**.
- **Advertising consent:** shows current choice and last-updated time/region. **Allow ads** / **Turn off ads** apply immediately. Turning off ads hides the slot and stops future ad requests. Link to the AdsJumbo privacy policy.
- **PixWright Premium:** shows Free/Premium status, **Manage Premium…** (opens the purchase dialog) and **Restore purchase**.
- **Development test mode (simulation):** visible only in Debug builds compiled with `DEV_TEST_MODE`. When enabled, the main header shows an amber **DEV TEST MODE** badge and Premium purchases are simulated locally. It never appears in Release or Store builds.

### About
- Version, publisher name, support email, license note, local-processing note.
- **Privacy policy** (opens the local HTML policy), **Third-party licenses** (shows bundled notices), **Check for updates** (explains that Store builds update via Microsoft Store and this build contacts no update server).

---

## 7. PixWright Premium — Remove Ads Forever

- **Price:** €1.99 one-time purchase (target price configured in Partner Center; final Store price may vary slightly by region/tax).
- **No subscription, no recurring charges, no trial that becomes paid.**
- **Benefits:** all advertisements removed permanently. Nothing else changes because every image tool is already included in the Free version.
- **Purchase:** click **Remove ads · €1.99** in the header → **Remove ads — €1.99**. Checkout is handled by the Microsoft Store; PixWright never sees or stores payment data.
- **Verification:** Premium is unlocked **only** after the Microsoft Store confirms an active durable add-on entitlement for your Microsoft account. A purchase click or an unverified “success” never unlocks Premium.
- **Restore purchase:** use **Restore purchase** in the Premium dialog or Settings → Advertising. It re-checks your Store entitlement (useful on a new PC or after reinstalling).
- **Returning from the Store:** PixWright re-checks entitlement when it regains focus and at startup. Offline, the Store can return a cached licence.
- **Cancel/failure handling:** cancelling shows “Purchase cancelled. No charge was made.” Network/server errors and unavailable Store services are explained without crashing; all image tools keep working for free.
- **Current pre-release behavior:** the real Store add-on ID is still a configuration placeholder (`YOUR_STORE_ADDON_PRODUCT_ID`). Until it is replaced with the real Partner Center Store ID, clicking purchase shows a clear “not configured” message and Premium stays locked.

### Development test mode (simulation only — not in Release builds)
Debug builds can enable **Settings → Advertising → Enable simulated purchases**. The Premium dialog then shows an amber **DEVELOPMENT TEST MODE — SIMULATION ONLY** panel:
- **Simulate successful purchase** — writes a local simulated entitlement, verification succeeds, ads disappear.
- **Simulate cancellation** — purchase cancelled, Premium stays locked.
- **Simulate network failure** — network error, Premium stays locked.
- **Simulate unverifiable 'success'** — Store reports success but no entitlement exists; PixWright refuses to unlock.
- **Reset simulated entitlement** — returns to Free mode and restores the banner slot.

Simulated entitlement persists across restarts only while simulation is enabled; it is stored in `dev-simulated-entitlement.json` and is never used by production code.

---

## 8. Privacy and safety

- 100% local image processing; no uploads, no accounts, no analytics.
- PixWright never sends images, file names, paths or conversion settings to the ad provider. Only the ad page URL (App ID + banner size) is loaded in WebView2 after consent.
- Ad links open in your default browser; internal navigation is restricted to the ad provider hosts and the configured ad page.
- PixWright runs as a standard user (`asInvoker`), never requests administrator rights, never disables Windows Defender or adds exclusions, never executes downloaded files.
- See `PrivacyPolicy.html` / `docs/PRIVACY_POLICY.md` for full details, including AdsJumbo’s role and your rights.

---

## 9. Installing the MSIX / Store notes

- The **MSIX in `dist/`** is a development-signed package with placeholder identity (`PixWright.DevPlaceholder`, publisher `CN=PixWrightDevPlaceholder`). It cannot be submitted to the Store as-is.
- Windows does **not** trust the self-signed development certificate by default; opening the dev MSIX directly without trusting that certificate fails with `0x800B0109` (root certificate not trusted). PixWright's build/test process does not alter Windows trust settings. For local sideload testing only, a developer may follow Microsoft's sideloading guidance to trust `packaging/dev-cert/PixWrightDev.cer` on a test machine; do not install the dev certificate on production machines.
- For Store publication, fill `packaging/store-identity.json` with the real Partner Center identity values, `adsJumboAppId`, and Store add-on ID, then rebuild the MSIX using `packaging/build_msix.ps1` and sign it with the real publisher certificate per Partner Center guidance (see `docs/STORE_SUBMISSION_CHECKLIST.md`).
- When installed from Microsoft Store, updates are delivered by the Store automatically.

---

## 10. Troubleshooting

| Symptom | What to do |
|---|---|
| An image shows **Invalid image** | The file is corrupt, empty, password-protected or not really JPG/PNG/WebP/BMP. Re-export it from its source app. |
| Output folder error | Choose a folder you can write to (for example inside Pictures). The status line and error dialog explain the problem. |
| Resize button reports invalid dimensions | Enter whole numbers 1–20,000, or turn resizing off. Remember images are not upscaled unless Allow upscaling is checked. |
| Ad banner is missing | You may have chosen “No thanks”, Premium may be active, live ads are not configured (dev placeholder), or no ad is currently available / you are offline. This never affects image processing. |
| Premium button shows “not configured” | The Store add-on ID placeholder has not been replaced yet in this pre-release build. |
| WebView2 Runtime missing | Live ads are disabled gracefully; image tools still work. Install “Microsoft Edge WebView2 Runtime” from Microsoft if you want live ads. |
| Need to reset settings | Close PixWright and delete `%LOCALAPPDATA%\PixWright\settings.json` (or use Reset/Settings). To clear ad browser data, delete `%LOCALAPPDATA%\PixWright\WebView2`. |
| Logs | `%LOCALAPPDATA%\PixWright\logs\pixwright.log` contains technical diagnostics (no image contents). |

---

## 11. Quick reference

| Feature | Where |
|---|---|
| Add files / folder / drag-drop | Main window |
| Choose format, quality, resize, output folder, background colour | Left Output settings card |
| Remove / clear queue | Queue toolbar and row × |
| Convert / Cancel | Queue footer |
| Before/After preview | Select a completed row |
| Theme, defaults, consent, Premium, About | Settings |
| Remove ads forever (€1.99 one-time) | Header **Remove ads** button |
