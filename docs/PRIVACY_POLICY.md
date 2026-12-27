# PixWright Privacy Policy

**Effective date:** 25 December 2026
**Applies to:** PixWright 1.0 for Windows (Image Converter & Compressor)

> This Markdown document mirrors the user-facing HTML privacy policy shipped with PixWright (`src/PixWright/PrivacyPolicy.html`, also published at `docs/privacy-policy.html`). If the two differ, the HTML version shipped with the application is authoritative.

## In short

PixWright converts, compresses and resizes your images locally on your PC. **Your images, file names and folder paths are never uploaded to us or shared with anyone.** This **Direct Edition** is free, contains no advertising and offers no purchases; it makes no network requests and creates no WebView2 profile. Sections below about AdsJumbo advertising and Microsoft Store purchases describe the optional Store-distributed build only and are not active in this Direct Edition.

## 1. Who we are

PixWright is an independently developed Windows application. For the EU/UK GDPR, the PixWright publisher is the controller for the limited local processing described here.

**Contact:** `support@example.com` *(placeholder — must be replaced with the publisher's real support address and legal details before public release)*.

## 2. Your images are processed locally

- PixWright reads images you add and writes converted copies to the output folder you choose. All decoding, resizing, flattening and encoding happen on your PC.
- **Images, thumbnails, file names, folder paths and conversion settings are never uploaded** by PixWright to us or to any advertising provider.
- Original files are never deleted, moved or overwritten.
- No account is required. Version 1.0 contains no analytics, crash-reporting or telemetry service.

## 3. Information stored locally

| Item | Location | Purpose |
|---|---|---|
| Settings (theme, language, output folder, format, quality, resize options, background colour) | `%LOCALAPPDATA%\PixWright\settings.json` | Remember preferences between sessions |
| Advertising consent choice, timestamp and region code from Windows regional settings | Same settings file | Honour your choice and keep a record of consent/withdrawal |
| Technical log entries (errors/diagnostics; no image content) | `%LOCALAPPDATA%\PixWright\logs\pixwright.log` | Diagnose problems on your own device |
| WebView2 cache, cookies and local storage used by the ad slot (only if you allow ads and live ads are active; not used in the Direct Edition) | `%LOCALAPPDATA%\PixWright\WebView2` | Standard embedded-browser storage; delete it while PixWright is closed to clear it |
| Development-only simulated entitlement flag (DEV_TEST_MODE builds only) | `%LOCALAPPDATA%\PixWright\dev-simulated-entitlement.json` | Test Premium flows without real purchases; never used in Release builds |

These files stay on your PC.

## 4. Advertising (optional Store-distributed build only)

**Direct Edition note:** the published Direct Edition does not include advertising at all. No consent dialog is shown, no ad page is requested from AdsJumbo, no WebView2 ad profile is created and no ad slot appears. The rest of this section describes only the dormant Store-distributed build.

All image tools are free. In the Free version of the Store-distributed build, one small horizontal banner can appear at the bottom of the main window. Ads never appear during processing, never cover buttons, never open pop-ups and never block work.

### Consent first

PixWright loads **no advertisement** until you explicitly choose **Allow ads** in the first-run consent dialog. Consent is requested from every user; users in the EEA, UK and Switzerland see an additional notice that their region requires explicit consent before advertising cookies/identifiers are used. You can change your choice any time in **Settings → Advertising**. If no live App ID is configured, PixWright shows a clearly labelled **development placeholder** instead — not an advertisement, no network request, no impression or revenue.

### Delivery

When live ads are active and you have allowed them, PixWright loads the AdsJumbo ad page (`https://adsjumbo.com/ad.php`) inside Microsoft Edge WebView2. PixWright sends only the configured App ID and banner size (e.g. 728×90). PixWright does not send your images, file names, folder paths, conversion settings or any identifiers derived from them.

### Data AdsJumbo and its partners may process

- IP address and approximate region derived from it;
- browser/device details sent by the web engine (user-agent, language, display context);
- the ad page URL and banner size requested;
- cookie, local-storage or similar identifiers set/read by AdsJumbo or its ad partners in the WebView2 profile;
- ad interaction events such as impressions and clicks (clicks open in your default browser).

Purposes may include ad delivery, measurement, fraud prevention and — where permitted and consented — personalisation. PixWright's legal basis is your consent (Art. 6(1)(a) GDPR and equivalents).

**Provider:** AdsJumbo is operated by RED KEY MANAGEMENT LIMITED, Nwms Center, 31 Southampton Row, Office 3.11, 3rd Floor, London, WC1B 5HJ, United Kingdom. Policies: <https://adsjumbo.com/privacypolicy>, <https://adsjumbo.com/technology-privacy>. Contact: info@adsjumbo.com. AdsJumbo's documentation states that the SDK itself sets no cookies, partner networks may use their own, and apps should ask for consent where required.

> **Transparency note:** PixWright does not control AdsJumbo's servers or creatives, and AdsJumbo's published privacy pages do not enumerate every technical field or all ad partners. The list above describes categories a web-based ad request can involve. Contact AdsJumbo for its exact practices and retention.

### Turning ads off

Choose **Turn off ads** in Settings → Advertising. PixWright immediately stops loading ads and hides the banner slot; all image features stay available. Withdrawal does not affect prior lawful processing. Delete `%LOCALAPPDATA%\PixWright\WebView2` (PixWright closed) to clear local WebView storage.

## 5. PixWright Premium purchases (optional Store-distributed build only)

**Direct Edition note:** the published Direct Edition offers no purchases, makes no Microsoft Store licence checks and sends no purchase data anywhere. The rest of this section describes only the dormant Store-distributed build.

PixWright Premium – Remove Ads Forever is a one-time durable add-on sold through Microsoft Store (target price €1.99; local taxes may apply). Microsoft processes purchase, payment and account data as store operator; PixWright never receives or stores payment details. To check Premium, PixWright calls the official `Windows.Services.Store.StoreContext` APIs and reads the licence tied to your Microsoft account; the result only controls whether the ad slot is shown. See the Microsoft Privacy Statement (<https://privacy.microsoft.com/privacystatement>).

## 6. Network connections

**Direct Edition:** the app itself makes no network connections. Only links you explicitly click (privacy policy, support email) open in your browser or email client. The connections below apply only to the dormant Store-distributed build.

- **AdsJumbo ad delivery** (consent + live configuration only): `adsjumbo.com`, plus hosts listed in AdsJumbo's documentation for creatives: `games.gamessumo.com`, `game.playjolt.com`, `games.gameyop.com`. Ad clicks open in your default browser under that site's policy.
- **Microsoft Store** (Premium checks/purchase only).
- **WebView2 Runtime**: Microsoft Edge component that may update itself per Microsoft settings. PixWright disables DevTools, context menus and browser accelerator keys in the ad control and uses a dedicated data folder.
- **Links you click** (privacy policies, support email) open in your browser/email client.
- Version 1.0 has no update server; Store installations update via Microsoft Store.

Offline, all image processing works normally; ads are hidden and Premium relies on cached Store licence if available.

## 7. Your rights

Depending on your jurisdiction (EEA/UK/Switzerland etc.) you may have rights to access, rectification, erasure, restriction, objection, portability, withdrawal of consent and complaint to a supervisory authority. PixWright transmits no personal data to the publisher in version 1.0, so the publisher holds no personal data about you. Delete local PixWright/WebView2 folders to erase local data. For AdsJumbo data contact info@adsjumbo.com; for Microsoft Store data use the Microsoft Privacy Statement. You can also email `support@example.com`.

## 8. Children

PixWright is a general-purpose utility not directed to children; we do not knowingly collect children's data. AdsJumbo requests that publishers of child-directed apps contact it before adding ads.

## 9. Security and retention

Images are processed in memory and written via temporary files removed after use. Settings stay until you delete them. AdsJumbo and Microsoft set their own retention; we do not receive their data.

## 10. International transfers

AdsJumbo is UK-based and Microsoft Store is global; requests may be processed outside your country under those providers' safeguards.

## 11. Changes

We may update this policy when PixWright changes; the effective date shows the revision. Material changes will be presented in the app or Store listing.

## 12. Contact

- Email: `support@example.com` *(placeholder — replace before release)*
- Publisher legal name and business address: to be inserted by the publisher before release
- AdsJumbo / advertising: RED KEY MANAGEMENT LIMITED, London, UK — info@adsjumbo.com
