# PixWright 1.0 — Monetization Configuration Guide

> **Status note (25 December 2026):** the owner decided **not** to publish on the Microsoft Store. The distributed **Direct Edition** disables both advertising and Store purchases through `packaging\direct-edition\pixwright.config.json` (`"advertising": { "enabled": false }`, `"store": { "enabled": false }`): no consent dialog, no ad slot/WebView2 profile, no Premium button, no Advertising settings tab and no Store calls. This guide is kept for reference for the dormant Store/ads mode only.

This guide explains exactly what is already implemented in PixWright and what the publisher must configure manually in the AdsJumbo and Microsoft Partner Center dashboards. **Nothing in this repository or build creates real ad impressions, real purchases, or revenue.** All account creation, agreements, identity verification, pricing and publication decisions must be made by the publisher.

---

## 1. Business model as implemented

| Tier | Price | What the user gets | What the publisher must configure |
|---|---|---|---|
| **PixWright Free** | Free | All image conversion, compression, resizing, presets, batch processing, previews and settings. One small optional banner at the bottom of the main window (728×90) once ads are live and consented. | AdsJumbo App ID + activation approval (optional for launch; without it the app shows a clearly labelled development placeholder). |
| **PixWright Premium – Remove Ads Forever** | €1.99 one-time (target price) | Permanently removes all advertisements. No other restrictions; no subscription; no trial that auto-charges. | Microsoft Store add-on (Durable, Forever) and its Store ID. Until configured, purchase is disabled with an explanatory message. |

**No fake ads, no fake purchases, no fabricated metrics.** Development test mode (Debug builds only) uses an explicit mock provider and never contacts the Store or AdsJumbo.

---

## 2. Advertising (AdsJumbo) — current status and setup

### What is implemented

- **Official current approach for WPF/.NET 8:** `Microsoft.Web.WebView2` + the AdsJumbo web ad page `https://adsjumbo.com/ad.php?size=728x90&app={AppId}`. The obsolete `.NET Framework` `AdsJumbo.WinForm.WPF` NuGet is **not** used.
- Source reference: AdsJumbo's official repository <https://github.com/AdsJumbo/AdsJumbo.com> (README and `AdsJumbo_WebView2_Example`, WPF .NET 8) and <https://adsjumbo.com/sdk>.
- **Modular service:** `src/PixWright/Services/AdvertisingService.cs`; pure decision policy in `src/PixWright.Core/Advertising/AdPolicy.cs`; URL/navigation policy in `AdUrlBuilder`.
- **Consent-first:** the ad page is not requested until the user explicitly chooses **Allow ads**. This applies to every region; EEA/UK/Swiss users receive an additional explicit-consent notice. Before consent, zero requests are made (verified by `tools/ad_integration_test.py`).
- **Never during processing:** when conversion starts, the banner is collapsed, the WebView2 navigates to `about:blank`, and refresh timers stop. It reloads after processing finishes (if still Free, consented and live-configured).
- **No-ad / failure handling:** `noad` postMessage, navigation failure, timeout (20 s) and WebView2 runtime absence all collapse the banner slot gracefully. The app works fully offline.
- **Clicks:** `NewWindowRequested` and top-level navigations away from AdsJumbo/configured host open in the user's **default browser** (HTTP/HTTPS only). Navigation inside the WebView is restricted to `adsjumbo.com`, `*.adsjumbo.com` and the configured ad-page host. Context menus, DevTools, status bar, browser accelerator keys, zoom and built-in error pages are disabled.
- **Refresh:** every `refreshSeconds` (default 60, clamped to 30–3600) only while the banner is loaded, the window is active and the user is still Free + consented.
- **No data leakage from images:** the service builds only the ad URL (banner size + App ID). It never receives or sends file names, paths, images, thumbnails or settings.
- **Dedicated WebView2 profile:** `%LOCALAPPDATA%\PixWright\WebView2` via `CoreWebView2CreationProperties.UserDataFolder`; no other browsing data is used.
- **Development placeholder:** if `advertising.appId` is a placeholder or `activationApproved` is `false`, the Free banner area shows a clearly labelled “DEVELOPMENT PLACEHOLDER — Live AdsJumbo ads are not active yet. No ad requests are sent.” This is **not** an ad and earns nothing. It is not shown in Premium.

### Publisher setup steps (AdsJumbo)

1. Create an AdsJumbo developer/publisher account: <https://adsjumbo.com/account/register.php>. Review and accept AdsJumbo's developer agreement yourself (do not delegate acceptance).
2. In the AdsJumbo dashboard, add the app **PixWright** (Windows desktop).
3. Copy the **App ID** generated for the app.
4. Integrate the App ID into PixWright:
   - **Portable/Release:** edit `pixwright.config.json` (in `src/PixWright/` and/or the published `dist/PixWright/pixwright.config.json`):
     ```json
     "advertising": {
       "provider": "AdsJumbo",
       "appId": "YOUR_REAL_ADSJUMBO_APP_ID",
       "bannerSize": "728x90",
       "activationApproved": false,
       "adPageUrlTemplate": "https://adsjumbo.com/ad.php?size={size}&app={appId}",
       "refreshSeconds": 60
     }
     ```
   - **MSIX builds:** put the App ID into `packaging/store-identity.json` (`adsJumboAppId`) — `packaging/build_msix.ps1` patches the packaged `pixwright.config.json` automatically.
5. Keep `activationApproved` **false** until AdsJumbo approves activation. In the AdsJumbo dashboard click **Request activation** for the app. Once approved, set `"activationApproved": true` (MSIX builder prints a reminder if you supplied an App ID while this is still false) and rebuild/re-publish.
6. Deploy and verify **without clicking ads**:
   - AdsJumbo's documentation states there is **no test mode**; every ad shown counts as a real impression and must not be clicked by the publisher (invalid clicks are not paid).
   - To verify logic without impressions, run `python tools/ad_integration_test.py`: it points `adPageUrlTemplate` at a local loopback server that only sends the documented `{"adsjumbo":1,"event":"noad"|"loaded"}` JSON via `window.chrome.webview.postMessage`, exactly like the official WPF example. It never requests `adsjumbo.com`.
   - After going live, open PixWright normally (do not click) and check the AdsJumbo dashboard later for impressions. PixWright does not report, estimate or fabricate impressions/revenue.
7. Privacy & compliance follow-up:
   - Replace placeholders in `PrivacyPolicy.html` / `docs/PRIVACY_POLICY.md` (support email, publisher legal identity) and publish the policy at a public HTTPS URL for the Store listing.
   - Re-check AdsJumbo's current privacy policy/terms before launch. Their published policies may change; PixWright's policy already states that AdsJumbo and its partners may process web request data (IP, device/browser details, cookies/local storage, ad interactions) and that PixWright cannot enumerate every partner.
   - If you later target children, contact AdsJumbo first as their documentation requires. PixWright is a general-purpose utility.
8. Firewall/allow-list hosts (per AdsJumbo documentation): `adsjumbo.com`, `games.gamessumo.com`, `game.playjolt.com`, `games.gameyop.com` over HTTPS. No CSP meta tag is needed for the WebView (the ad page is a top-level document, not embedded in PixWright HTML).
9. If the App ID is wrong, not activated, offline, or no ad exists for the size, the banner hides itself; the app remains fully functional.

### Configuration keys (advertising)

| Key | Meaning | Default |
|---|---|---|
| `provider` | Informational; AdsJumbo is the implemented provider | `"AdsJumbo"` |
| `appId` | AdsJumbo App ID. Any value containing `YOUR_`, `REPLACE_WITH` or `TODO` (or empty) is treated as not configured | `"YOUR_ADSJUMBO_APP_ID"` |
| `bannerSize` | Passed as `{size}`; `728x90` fits the 728×90 slot | `"728x90"` |
| `activationApproved` | Must be `true` (after AdsJumbo approval) before any live request | `false` |
| `adPageUrlTemplate` | Must be HTTP(S), contain `{size}` and `{appId}`. Keep the default in production | `https://adsjumbo.com/ad.php?size={size}&app={appId}` |
| `refreshSeconds` | Banner refresh interval, 30–3600 s | `60` |

### Explicit red lines

- Do not ship a config with `activationApproved: true` and a fake App ID or a localhost template. Production config must use the real AdsJumbo URL + approved App ID.
- Do not click your own live ads or automate interactions with real ads.
- Do not describe the development placeholder as an advertisement or count it as an impression.
- Do not use a fake/placeholder privacy policy in a public Store listing.

---

## 3. Premium (Microsoft Store durable add-on) — current status and setup

### What is implemented

- **Official APIs:** `Windows.Services.Store.StoreContext` from the Windows SDK, targeted via `net8.0-windows10.0.19041.0` (minimum OS 10.0.17763.0).
- **Desktop window initialization:** the production provider (`src/PixWright.Core/Monetization/StorePurchaseProvider.cs`) creates `StoreContext.GetDefault()` and calls `WinRT.Interop.InitializeWithWindow.Initialize(context, hwnd)` with the main window handle, as required for WPF/desktop apps (Microsoft Learn: “Using the StoreContext class with the Desktop Bridge”).
- **Entitlement check (never a local flag):** `GetAppLicenseAsync()` → `StoreAppLicense.AddOnLicenses`. Per Microsoft documentation, `AddOnLicenses` maps **the add-on SKU’s Store ID** → `StoreLicense` for durable add-ons the user is entitled to. PixWright checks the configured Store ID as the dictionary key (with a fallback matching `InAppOfferToken`) and requires `StoreLicense.IsActive == true`.
- **Purchase:** `StoreContext.RequestPurchaseAsync(storeId)` is invoked on the UI thread (the entitlement service deliberately does not use `ConfigureAwait(false)` before calling the provider) with the main window as dialog owner.
- **Verification after purchase:** `EntitlementService.PurchaseAsync` never unlocks on `StorePurchaseStatus.Succeeded`/`AlreadyPurchased` alone. It immediately calls `CheckEntitlementAsync()` and unlocks **only** if an active licence is returned. If verification fails or is unavailable, Premium stays locked and the dialog explains why.
- **Startup / restore / return from Store:** entitlement is checked at startup (`MainWindow.Window_Loaded`), on **Restore purchase** (Premium dialog and Settings → Advertising), and again when the window is re-activated after at least 15 s while Free (covers returning from the Store UI).
- **Temporary outages:** a previously verified Premium state in the running session is not revoked by `StoreUnavailable`/`ProductNotConfigured`; an explicit `NotOwned` response does set Free state.
- **Cancelled / failed purchases:** `NotPurchased`/cancelled, network error, server error, Store unavailable and unconfigured product are handled with clear messages; Premium is never unlocked.
- **Immediate ad removal:** `AdvertisingService` listens to `EntitlementService.Changed`; on verified Premium the banner collapses immediately and WebView2 navigates to `about:blank`.
- **Premium UI:** header button **Remove ads · €1.99** (switches to a green “Premium active” state), Premium dialog with benefits, price, purchase/restore buttons, privacy links, and the clearly labelled development simulation panel only in Debug `DEV_TEST_MODE` builds.
- **No subscriptions:** there is no code path for recurring billing, trials or subscriptions. Premium is a single durable add-on.

### Partner Center configuration steps (publisher must do this)

1. **Developer account:** register at <https://storedeveloper.microsoft.com/> (free onboarding; identity verification required).
   - **Individual account:** cheapest/free for a solo developer; publisher display name is the verified individual/developer name; not suitable if you need a company name as publisher.
   - **Company account:** required if the app is published as a business/company or you need a company publisher identity; requires verified legal business information (and possibly D-U-N-S/legal documents) and may involve fees — verify current Microsoft requirements. **Do not invent a company identity or select a wrong account type.** If PixWright is a commercial business product, use a properly verified Company account.
2. **Reserve the app name** “PixWright” and create the app in Partner Center.
3. From **App identity**, copy:
   - `Package/Identity/Name` (e.g. `12345YourPublisher.PixWright`) → `identityName`
   - `Package/Identity/Publisher` (`CN=...GUID`) → `publisher`
   - `Publisher display name` → `publisherDisplayName`
   - App **Store ID** for the app listing (not the add-on) as needed for Store links.
4. Create a **Store listing** in English (see `docs/STORE_LISTING.md` for ready copy and `docs/STORE_SUBMISSION_CHECKLIST.md` for all fields/assets).
5. **Create the add-on** in Partner Center:
   - Add-on type: **Durable**
   - Product lifetime: **Forever**
   - Name: **PixWright Premium - Remove Ads Forever**
   - Product ID (developer-defined token): e.g. `PixWrightRemoveAds`
   - **Store ID** (generated 12-character alphanumeric ID, e.g. `9NXXXXXXXXXX`) — this is what PixWright needs.
   - Base price: **€1.99** (one-time purchase; select markets; prices in other currencies are derived by Partner Center and may be adjusted).
   - No subscription, no recurring charges.
   - Make sure the add-on is included in the same submission as the app.
6. Put the add-on **Store ID** into configuration:
   - Edit `pixwright.config.json` → `"store": { "productId": "9NXXXXXXXXXX", "productName": "PixWright Premium - Remove Ads Forever", "displayPrice": "€1.99" }`, or
   - Put it in `packaging/store-identity.json` as `storeAddonProductId`; `build_msix.ps1` patches the packaged config.
   - `StoreConfig.IsConfigured` accepts a 12-character alphanumeric Store ID. A placeholder (`YOUR_...`) means purchases stay disabled with an explanatory message (verified in Release tests).
7. **Package identity & signing:** fill `packaging/store-identity.json` with the real identity values. Build the MSIX with `packaging/build_msix.ps1` and sign it. Use your real code-signing certificate (or the certificate flow recommended by Partner Center) for submission — the bundled `PixWrightDev` certificate is **development-only** and untrusted. Never publish without your approval.
8. **Testing real purchases (requires Store association):**
   - Store APIs only return real licences when the app package identity matches the published app and is installed/recognized through the Store (or an appropriate Store dev/test environment). Sideloaded dev-placeholder builds return `StoreUnavailable`/not owned, handled gracefully.
   - Use Partner Center’s test/private audience options (e.g., a hidden submission / package flight and test accounts) per current Microsoft guidance.
   - Add-ons can be tested via Store-associated package builds; do not use production customers as testers.
   - Local development without Partner Center: use Debug `DEV_TEST_MODE` mock flows (cancelled, network error, unverifiable success, verified success, reset, persistence) — already covered by Core and UI tests.
9. **After purchase:** confirm the Premium dialog shows “Purchase verified…”, the header turns green (“Premium active”), the banner disappears immediately, restart keeps Premium (Store licence check), and “Restore purchase” works for the same Microsoft account on another install.
10. **Store fees/payout/tax:** review current Microsoft terms in Partner Center; PixWright code makes no assumptions about net revenue.

### Store ID vs Product ID (important)

- `RequestPurchaseAsync` and `AddOnLicenses` keys use the **Store ID** generated by Partner Center for the add-on.
- The developer-defined **Product ID** appears in `InAppOfferToken` and is not sufficient for purchase. Enter the **Store ID** in `store.productId`.
- `StorePurchaseProvider` logs and surfaces errors without crashing if the ID is wrong/unavailable.

### Configuration placeholders summary

| Placeholder | File(s) | Replace with |
|---|---|---|
| `YOUR_ADSJUMBO_APP_ID` | `src/PixWright/pixwright.config.json`, `packaging/store-identity.example.json` | AdsJumbo App ID after creating the app |
| `activationApproved: false` | `src/PixWright/pixwright.config.json` | `true` only after AdsJumbo approves activation |
| `YOUR_STORE_ADDON_PRODUCT_ID` | `src/PixWright/pixwright.config.json` | Microsoft Store ID of the durable add-on (12 chars) |
| `YOUR_PARTNER_CENTER_PACKAGE_IDENTITY_NAME` / `CN=YOUR_PARTNER_CENTER_PUBLISHER_GUID` / `YOUR_PUBLISHER_DISPLAY_NAME` | `packaging/store-identity.example.json` | Real values from Partner Center → App identity |
| `support@example.com` | `pixwright.config.json`, `PrivacyPolicy.html`, docs | Real support email |
| `support@example.com` / legal entity line | `PrivacyPolicy.html`, `docs/PRIVACY_POLICY.md` | Real support email and publisher legal details; host policy at public HTTPS URL |
| `PixWright Development` / `PixWright.DevPlaceholder` (MSIX builder defaults) | `packaging/build_msix.ps1` defaults | Only use real identity via `store-identity.json` for submission |

---

## 4. Test matrix for monetization (no spend, no real impressions)

| Scenario | Where tested | Expected result |
|---|---|---|
| Free + consent granted + no live config | Core `AdPolicy` tests, UI smoke, Release test | Labelled dev placeholder; no network requests |
| Free + consent unknown/denied + live config | Core policy tests, `ad_integration_test.py` | Zero ad requests before Allow; noads hidden after decline |
| `noad` event | `ad_integration_test.py` (loopback protocol) | Banner hidden gracefully |
| `loaded` event | `ad_integration_test.py` (loopback blank test page) | WebView2 slot visible |
| Network failure (closed loopback port) | `ad_integration_test.py` | Banner hidden, warning logged, app responsive |
| Processing | UI smoke (48-image batch) | Banner collapsed/offscreen while converting; returns after |
| Simulated Premium success | UI smoke (Debug `DEV_TEST_MODE`) | Verified mock entitlement → ads removed immediately |
| Simulated cancellation / network / unverifiable success | UI smoke + Core tests | Never unlocks |
| Simulated Premium persistence + reset | UI smoke | Persists across restart with DEV badge; reset restores Free + banner |
| Production provider with placeholder Store ID | Core tests, Release test | Purchase click shows “not configured”; never unlocks |
| Real Store purchase / real AdsJumbo impression | **Not executed** | Requires real publisher accounts/IDs/Store association; must be performed by the publisher after setup, without clicking ads. |

---

## 5. Common pitfalls

- **Using the .NET Framework AdsJumbo NuGet** on .NET 8 — not supported; this project uses WebView2 instead.
- **Setting `activationApproved: true` before AdsJumbo approval** — live codes are served only after approval, but do not enable production requests before approval.
- **Clicking your own ads to “test”** — counts as invalid/fraudulent activity; AdsJumbo has no test mode. Use the loopback protocol test.
- **Entering the add-on Product ID instead of the Store ID** — purchase and licence lookup will not work.
- **Submitting the dev MSIX** — it uses `PixWright.DevPlaceholder` identity and a self-signed cert; Partner Center will reject it or the app will not associate with the Store listing.
- **Forgetting to publish the privacy policy at a public URL** — a Store listing requires a valid privacy policy URL; the local HTML is for the app dialog, not a public URL.
- **Enabling development test mode in production** — impossible in Release builds: the option and mock provider path are compiled only under `DEV_TEST_MODE` in Debug; Release UI smoke verifies no simulation controls exist.
