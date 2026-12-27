# PixWright 1.0 — Microsoft Store Submission Checklist

> **Status note (25 December 2026):** the owner decided **not** to publish on the Microsoft Store. The project is distributed as the free **Direct Edition** (ads and Store purchases disabled via `packaging\direct-edition\pixwright.config.json`). This checklist is kept only for reference in case the Store route is ever revisited; none of the Store steps were performed.

Status as delivered: **development/pre-submission package is ready; Store publication has NOT been performed.** Do not publish without the publisher's explicit approval. Complete the items marked **[Publisher]** manually.

Official references:
- Store developer onboarding: <https://storedeveloper.microsoft.com/>
- App identity values: Partner Center → Apps and features → Product identity
- Add-ons: Partner Center → Add-on submission (Durable / Forever)
- Store policies and current pricing/payout terms: review in Partner Center (do not rely on this checklist as legal advice)

---

## A. Account and identity [Publisher]

- [ ] Register a Microsoft Partner Center / Store developer account (free onboarding; identity verification required).
- [ ] Choose the **correct account type**:
  - **Individual** — for a solo developer publishing under their verified name.
  - **Company** — required if PixWright is published as a business/company or a company publisher name is needed; requires real verified legal business details (and possibly additional verification/fees — check current Microsoft requirements).
- [ ] Do **not** invent a company name, address, tax ID or identity documents. Use real details only.
- [ ] Complete identity verification and any tax/payout setup required by Partner Center.

## B. App reservation and identity [Publisher]

- [ ] Reserve the name **PixWright** (or an available variant if taken).
- [ ] Copy from Partner Center → App identity:
  - [ ] Package/Identity/Name → `identityName`
  - [ ] Package/Identity/Publisher → `publisher` (e.g. `CN=...GUID`)
  - [ ] Publisher display name → `publisherDisplayName`
  - [ ] App Store ID (for Store links)
- [ ] Copy `packaging/store-identity.example.json` to `packaging/store-identity.json` and fill real values (plus AdsJumbo App ID, add-on Store ID, support email when available).
- [ ] Never edit the committed example with false data; `store-identity.json` is the publisher's private configuration (consider adding it to `.gitignore` if the repo is public).

## C. App package (MSIX)

- [ ] Publish Release self-contained app:
  ```powershell
  dotnet publish src\PixWright\PixWright.csproj -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o dist\PixWright
  Remove-Item dist\PixWright\Microsoft.Web.WebView2.*.xml -ErrorAction SilentlyContinue
  ```
- [ ] Verify `dist\PixWright\pixwright.config.json` contains the real AdsJumbo App ID (if already approved) and real Store add-on ID, or confirm they will be patched from `packaging\store-identity.json`.
- [ ] Build the MSIX with real identity:
  ```powershell
  powershell -ExecutionPolicy Bypass -File packaging\build_msix.ps1 -ConfigPath packaging\store-identity.json
  ```
  (or pass `-IdentityName`, `-Publisher`, `-PublisherDisplayName`, `-Version`).
- [ ] Use a **real code-signing certificate** matching the publisher identity for the Store submission (or follow Partner Center's current signing instructions). The repository's `packaging/dev-cert/PixWrightDev.pfx` is **development-only and untrusted**; remove any dev-signed MSIX from Store upload.
- [ ] Verify the MSIX: correct `Identity Name`, `Publisher`, `Version` (1.0.0.0), `ProcessorArchitecture="x64"`, `runFullTrust` + `internetClient`, logos present, icon shows correctly.
- [ ] Increment Version for every Store submission.

## D. Add-on (Premium) [Publisher]

- [ ] In Partner Center create add-on:
  - Type: **Durable**
  - Product lifetime: **Forever**
  - Name: **PixWright Premium - Remove Ads Forever**
  - Product ID: e.g. `PixWrightRemoveAds`
  - Store ID: generated 12-char ID → put into `store-identity.json` → `storeAddonProductId`
  - Base price: **€1.99** (one-time; no subscription/recurring charges)
  - Markets/pricing as desired; confirm local tax handling in Partner Center.
- [ ] Include the add-on in the same submission as the app.
- [ ] Rebuild the MSIX after adding the Store add-on ID (packager patches `pixwright.config.json`).
- [ ] Test with a Store-associated private flight/test group per current Microsoft guidance (real entitlements cannot be verified with a dev-placeholder sideload).

## E. Store listing content [Publisher]

- [ ] English (United States) listing language (add more languages later if desired; app UI is English).
- [ ] Product name: **PixWright — Image Converter & Compressor** (within length limits).
- [ ] Short description and full description from `docs/STORE_LISTING.md` (review for accuracy; keep claims truthful).
- [ ] Keywords from `docs/STORE_LISTING.md`.
- [ ] Category: **Photo & video** (or most appropriate current category).
- [ ] Age rating questionnaire (IARC) — PixWright is a general-purpose utility; answer truthfully. Consider noting ads in the questionnaire (Free version may show a banner after consent, no age-restricted content is produced by PixWright; AdsJumbo states “Age Safe Ads”).
- [ ] Privacy policy URL: host the finalized HTML policy at a public HTTPS URL and enter it in Partner Center **[Publisher — placeholder currently: none]**.
- [ ] Support contact: real support email and/or support URL **[Publisher — placeholder `support@example.com`]**.
- [ ] Copyright/legal info: real publisher/legal details.
- [ ] Additional license terms (optional): PixWright commercial EULA if desired; third-party notices are bundled.
- [ ] “This app uses ads” / IAP declarations according to Partner Center fields (Free with optional banner; Premium IAP).

## F. Visual assets

- [ ] Store logo 300×300 PNG: `assets/store/StoreLogo-300.png` (also `assets/icon-1024.png` master).
- [ ] Package logos (included in MSIX): `packaging/Assets/Square44x44Logo.png`, `Square150x150Logo.png`, `Wide310x150Logo.png`, `LargeTile.png`, `StoreLogo.png`, `SplashScreen.png`, plus `.scale-200` variants.
- [ ] Screenshots (1920×1080 PNG) from real app captures: `assets/store/screenshots/` (see list below).
- [ ] Optional promotional art: `assets/store/BoxArt-1080.png`, `PosterArt-720x1080.png`, `HeroArt-2400x1200.png` (generated brand art; replace/refresh if branding changes).
- [ ] Review screenshots for any real personal paths/test data: final Store screenshots should use clean sample content. (Current captures use the project's own sample images; paths visible in queue rows are from the local test machine — consider cropping or re-capturing with generic paths before public submission.)

## G. Capabilities, privacy and compliance review [Publisher]

- [ ] `internetClient` justification: optional AdsJumbo banner (after consent), Microsoft Store licence checks, opening ad links in default browser.
- [ ] `runFullTrust` justification: packaged WPF desktop application (required for desktop bridge/full-trust Win32 apps).
- [ ] Privacy policy hosted publicly and linked in Partner Center; placeholders replaced (support email, publisher identity, legal entity/address).
- [ ] Confirm GDPR/UK/Swiss consent flow remains accurate with AdsJumbo's current policies; review AdsJumbo developer agreement and privacy policy yourself.
- [ ] Confirm app does not claim “no data processed” while ads are enabled — policy explains AdsJumbo/web data categories honestly.
- [ ] Confirm no secrets/API keys/test credentials are in the package or repository.
- [ ] Confirm package does not disable Defender, request admin, execute downloads, or collect unrelated files.
- [ ] Confirm development test mode is absent from Release (`DEV_TEST_MODE` not defined) and no mock entitlement file/default exists in the package.
- [ ] Confirm `activationApproved` and real App ID state is intentional (either placeholder disabled or approved live ads).

## H. Certification notes (paste/adapt in Partner Center)

Suggested notes for reviewers:
- PixWright processes all images locally; no account or sign-in is required.
- The Free version requests explicit opt-in consent before any ad is loaded. If ads are not configured/available, the banner slot hides automatically.
- Banner ads are loaded only in Microsoft Edge WebView2 from AdsJumbo; clicks open in the default browser.
- Premium is a durable one-time add-on (€1.99) that removes ads; all image features are free.
- No admin rights are required. The app works fully offline.
- Store product ID and publisher identity must be the final ones (not `DevPlaceholder`).

## I. Release notes

Use `docs/RELEASE_NOTES.md` content in the “What's new in this version” field.

## J. Submission and publishing [Publisher]

- [ ] Upload the final signed MSIX (or `.msixupload` produced by your Store packaging flow) to the submission.
- [ ] Review pricing and availability (Free base app; €1.99 add-on).
- [ ] Choose visibility/audience (public or private flight for testing).
- [ ] **Do not click Publish without explicit approval.**
- [ ] After certification/publishing, download and install from the Store on a clean machine; verify ads/consent, Premium purchase/restore, and image conversion.
- [ ] Update the public privacy policy URL, support email and Store link in app config/About docs if any change.

## K. Post-publication verification

- [ ] Store install launches without prompts/errors; icon and name correct.
- [ ] Consent dialog appears on first run; Allow ads loads live banner (do not click); No thanks hides it.
- [ ] Purchase €1.99 via Store test account; Premium verifies, ads hide immediately, restart stays Premium, Restore works on a second device.
- [ ] Uninstall/reinstall keeps entitlement via Microsoft account.
- [ ] Crash/telemetry: none built in; monitor Store health reports and AdsJumbo dashboard.
- [ ] Submit updates with incremented Version; Store delivers updates automatically.
