# PixWright 1.0 — Third-Party Licenses and Notices

Effective date: 25 December 2026

PixWright uses only free development tools and libraries whose licenses permit commercial distribution. No paid libraries, paid developer tools, or GPL/AGPL components are used. SQLite is not used.

The shipped application notice file is `ThirdPartyNotices.txt`; full license texts are bundled in the `Licenses` folder next to the application executable and inside the MSIX package.

## Runtime and shipped components

| Component | Version | Copyright / author | License | Commercial redistribution |
|---|---|---|---|---|
| .NET 8 runtime (self-contained publish) | 8.0.x (built with SDK 8.0.428) | .NET Foundation and Contributors; Microsoft Corporation | MIT | Yes |
| Windows Presentation Foundation (WPF) | .NET 8 | .NET Foundation and Contributors; Microsoft Corporation | MIT | Yes |
| SkiaSharp | 3.119.1 | Xamarin, Inc.; Microsoft Corporation | MIT (NuGet license expression: `MIT`) | Yes |
| SkiaSharp.NativeAssets.Win32 | 3.119.1 | Xamarin, Inc.; Microsoft Corporation | MIT (NuGet license expression: `MIT`); bundles Skia and other permissive third-party components | Yes |
| Microsoft Edge WebView2 SDK | 1.0.4443.33 | Microsoft Corporation | BSD 3-Clause (license file inside NuGet package) | Yes |
| Microsoft Edge WebView2 Evergreen Runtime | installed by Microsoft on Windows | Microsoft Corporation | Microsoft terms; not bundled by PixWright | Provided by Microsoft on the user's PC |

### Notes

- **SkiaSharp / Skia** are used for real decoding and encoding of JPG, PNG, WebP and BMP (BMP output is written by PixWright's own 24-bit BMP encoder using Skia pixels). SkiaSharp's native library incorporates third-party components under permissive licenses (ANGLE, HarfBuzz, Skia/BSD, libpng, libjpeg-turbo, libwebp, zlib, etc.). The complete notices supplied with the NuGet package are bundled at `Licenses/SkiaSharp-THIRD-PARTY-NOTICES.txt` (also copied into `docs/licenses/`).
- **WebView2 SDK**: the `Microsoft.Web.WebView2` NuGet package ships its own `LICENSE.txt` (BSD 3-Clause style, reproduced at `Licenses/WebView2-LICENSE.txt`). The Evergreen WebView2 Runtime is a Microsoft OS component present on Windows 10/11 or installed by the user from Microsoft; PixWright does not redistribute the runtime itself.
- **.NET 8**: self-contained publish includes the .NET runtime and WPF. Microsoft's third-party notices for the runtime and WPF are bundled at `Licenses/dotnet-runtime-THIRD-PARTY-NOTICES.txt` and `Licenses/dotnet-wpf-THIRD-PARTY-NOTICES.txt`.
- **Microsoft Store APIs** (`Windows.Services.Store`, including `StoreContext`) are operating-system APIs used for Premium entitlement checks and purchases. They are not a bundled library. Payment processing is performed by Microsoft.

## Development, build, and test-only components (not shipped inside the app package)

| Component | Version | License | Use |
|---|---|---|---|
| xUnit.net (`xunit`) | 2.9.2 | Apache License 2.0 | Automated unit/integration test suite |
| `xunit.runner.visualstudio` | 2.8.2 | Apache License 2.0 | Test runner integration |
| `Microsoft.NET.Test.Sdk` | 17.11.1 | MIT | Running tests with `dotnet test` |
| Microsoft.Windows.SDK.BuildTools | 10.0.26100.1742 | Microsoft license terms (NuGet; not redistributed) | `makeappx.exe` / `signtool.exe` to pack and sign the MSIX |
| .NET 8 SDK | 8.0.428 | MIT | Compiler and SDK (free) |
| Python | 3.11.9 | PSF License | QA automation, asset and sample generation (not part of app) |
| Pillow | 12.x (installed via pip) | MIT-CMU / HPND | Icon, Store art, sample image generation, screenshot composition |
| uiautomation (Python package) | 2.0.29 | Apache License 2.0 | UI automation tests |
| PyPI `pip` | — | MIT | Installing test-only Python packages |

## Third-party online services

| Service | Operator | Role | Notes |
|---|---|---|---|
| AdsJumbo | RED KEY MANAGEMENT LIMITED, Nwms Center, 31 Southampton Row, Office 3.11, 3rd Floor, London, WC1B 5HJ, United Kingdom | Banner advertising in the Free version | Loaded only after explicit user consent and only when the publisher configures an approved App ID. No AdsJumbo code is bundled in PixWright; the ad page is loaded in WebView2. <https://adsjumbo.com/privacypolicy> · <https://adsjumbo.com/technology-privacy> · info@adsjumbo.com |
| Microsoft Store | Microsoft Corporation | Premium purchase, entitlement, distribution, WebView2 Runtime | <https://privacy.microsoft.com/privacystatement> |

No revenue, impressions, purchase counts, or analytics are fabricated anywhere in PixWright. Development builds do not request real ads and use a written warning instead of fake advertisements.

## Full license texts bundled with the project

- `Licenses/SkiaSharp-LICENSE.txt` — MIT (Xamarin/Microsoft)
- `Licenses/SkiaSharp-THIRD-PARTY-NOTICES.txt` — full third-party notices for the native SkiaSharp library
- `Licenses/WebView2-LICENSE.txt` — WebView2 SDK license
- `Licenses/Apache-2.0.txt` — Apache License 2.0 (xUnit)
- `Licenses/dotnet-runtime-THIRD-PARTY-NOTICES.txt`
- `Licenses/dotnet-wpf-THIRD-PARTY-NOTICES.txt`

These files are located in `src/PixWright/Licenses/` in the source tree, copied to `docs/licenses/`, and published alongside the executable.
