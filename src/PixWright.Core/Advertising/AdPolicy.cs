using PixWright.Core.Models;
using PixWright.Core.Services;

namespace PixWright.Core.Advertising;

public enum AdSlotState
{
    HiddenPremium,
    HiddenProcessing,
    NeedsConsent,
    ConsentDeclined,
    DevelopmentPlaceholder,
    ReadyToLoad,
    HiddenRuntimeMissing,
    Loaded,
    HiddenNoAd,
    HiddenNetworkUnavailable,
    HiddenPublisherDisabled
}

public sealed record AdPolicyContext(
    bool IsPremium,
    bool IsProcessing,
    AdConsentStatus Consent,
    bool LiveAdsConfigured,
    bool RuntimeAvailable,
    bool AdsEnabled = true);

public static class AdPolicy
{
    /// <summary>
    /// Decides what the bottom banner slot should show before any network request is made.
    /// No ad page is ever loaded unless consent is granted, ads are live-configured, the user is
    /// not premium, and no image processing is in progress.
    /// </summary>
    public static AdSlotState Evaluate(AdPolicyContext context)
    {
        if (!context.AdsEnabled)
        {
            return AdSlotState.HiddenPublisherDisabled;
        }

        if (context.IsPremium)
        {
            return AdSlotState.HiddenPremium;
        }

        if (context.IsProcessing)
        {
            return AdSlotState.HiddenProcessing;
        }

        switch (context.Consent)
        {
            case AdConsentStatus.Unknown:
                return AdSlotState.NeedsConsent;
            case AdConsentStatus.Denied:
                return AdSlotState.ConsentDeclined;
            case AdConsentStatus.Granted:
                break;
            default:
                return AdSlotState.NeedsConsent;
        }

        if (!context.LiveAdsConfigured)
        {
            return AdSlotState.DevelopmentPlaceholder;
        }

        if (!context.RuntimeAvailable)
        {
            return AdSlotState.HiddenRuntimeMissing;
        }

        return AdSlotState.ReadyToLoad;
    }

    public static bool IsSlotVisible(AdSlotState state) => state is
        AdSlotState.NeedsConsent
        or AdSlotState.DevelopmentPlaceholder
        or AdSlotState.ReadyToLoad
        or AdSlotState.Loaded;

    public static bool IsAdNetworkActive(AdSlotState state) => state is AdSlotState.ReadyToLoad or AdSlotState.Loaded;
}

public static class AdUrlBuilder
{
    public static string Build(AdvertisingConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (string.IsNullOrWhiteSpace(config.AdPageUrlTemplate))
        {
            throw new InvalidOperationException("The advertising URL template is not configured.");
        }

        string size = string.IsNullOrWhiteSpace(config.BannerSize) ? "728x90" : config.BannerSize.Trim();
        string url = config.AdPageUrlTemplate
            .Replace("{size}", Uri.EscapeDataString(size), StringComparison.Ordinal)
            .Replace("{appId}", Uri.EscapeDataString(config.AppId.Trim()), StringComparison.Ordinal);

        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException("The advertising URL template produced an invalid HTTP(S) address.");
        }

        return uri.AbsoluteUri;
    }

    public static bool IsAllowedInsideWebView(Uri uri, AdvertisingConfig config)
    {
        if (uri.Scheme == "about")
        {
            return true;
        }

        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

        if (uri.Host.Equals("adsjumbo.com", StringComparison.OrdinalIgnoreCase)
            || uri.Host.EndsWith(".adsjumbo.com", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // Allows a locally configured ad page for integration tests without ever requesting real ads.
        try
        {
            if (Uri.TryCreate(Build(config), UriKind.Absolute, out Uri? configured)
                && string.Equals(uri.Host, configured.Host, StringComparison.OrdinalIgnoreCase)
                && uri.Port == configured.Port)
            {
                return true;
            }
        }
        catch (InvalidOperationException)
        {
            // Invalid template: nothing is allowed inside the WebView.
        }

        return false;
    }
}
