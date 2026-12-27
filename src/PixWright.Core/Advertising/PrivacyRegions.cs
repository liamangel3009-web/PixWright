using System.Globalization;

namespace PixWright.Core.Advertising;

public static class PrivacyRegions
{
    // EEA member states plus Iceland, Liechtenstein, Norway, the United Kingdom and Switzerland.
    private static readonly HashSet<string> EnhancedConsentNoticeRegions = new(StringComparer.OrdinalIgnoreCase)
    {
        "AT", "BE", "BG", "HR", "CY", "CZ", "DK", "EE", "FI", "FR", "DE", "GR", "HU", "IE",
        "IT", "LV", "LT", "LU", "MT", "NL", "PL", "PT", "RO", "SK", "SI", "ES", "SE",
        "IS", "LI", "NO", "GB", "CH"
    };

    public static string DetectRegionCode()
    {
        try
        {
            return RegionInfo.CurrentRegion.TwoLetterISORegionName.ToUpperInvariant();
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }

    public static bool HasEnhancedConsentNotice(string? regionCode) =>
        !string.IsNullOrWhiteSpace(regionCode) && EnhancedConsentNoticeRegions.Contains(regionCode.Trim());
}
