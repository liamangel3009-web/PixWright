using System.Text.Json;
using System.Text.RegularExpressions;

namespace PixWright.Core.Services;

public sealed class AdvertisingConfig
{
    public bool Enabled { get; set; } = true;
    public string Provider { get; set; } = "AdsJumbo";
    public string AppId { get; set; } = "YOUR_ADSJUMBO_APP_ID";
    public string BannerSize { get; set; } = "728x90";
    public bool ActivationApproved { get; set; } = false;
    public string AdPageUrlTemplate { get; set; } = "https://adsjumbo.com/ad.php?size={size}&app={appId}";
    public int RefreshSeconds { get; set; } = 60;

    public bool IsLiveConfigured =>
        Enabled
        && ActivationApproved
        && !IsPlaceholderValue(AppId)
        && !string.IsNullOrWhiteSpace(AdPageUrlTemplate)
        && AdPageUrlTemplate.Contains("{appId}", StringComparison.Ordinal)
        && AdPageUrlTemplate.Contains("{size}", StringComparison.Ordinal);

    public static bool IsPlaceholderValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        string trimmed = value.Trim();
        return trimmed.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase)
            || trimmed.Contains("YOUR_ADSJUMBO", StringComparison.OrdinalIgnoreCase)
            || trimmed.Contains("REPLACE_WITH", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("TODO", StringComparison.OrdinalIgnoreCase);
    }
}

public sealed class StoreConfig
{
    public bool Enabled { get; set; } = true;
    public string ProductId { get; set; } = "YOUR_STORE_ADDON_PRODUCT_ID";
    public string ProductName { get; set; } = "PixWright Premium - Remove Ads Forever";
    public string DisplayPrice { get; set; } = "€1.99";

    private static readonly Regex StoreIdPattern = new("^[A-Za-z0-9]{12}$", RegexOptions.Compiled);

    public bool IsConfigured => Enabled && StoreIdPattern.IsMatch(ProductId?.Trim() ?? string.Empty);
}

public sealed class AppConfig
{
    public AdvertisingConfig Advertising { get; set; } = new();
    public StoreConfig Store { get; set; } = new();
    public string SupportEmail { get; set; } = "support@example.com";
    public string PublisherName { get; set; } = "PixWright";
    public string UpdateUrl { get; set; } = "https://www.microsoft.com/store/apps";
    public string AdsJumboPrivacyUrl { get; set; } = "https://adsjumbo.com/privacypolicy";
}

public static class ConfigService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static AppConfig Load(string? path = null)
    {
        string filePath = path ?? AppPaths.ConfigFile;
        try
        {
            if (File.Exists(filePath))
            {
                string json = File.ReadAllText(filePath);
                var config = JsonSerializer.Deserialize<AppConfig>(json, SerializerOptions);
                if (config != null)
                {
                    config.Advertising ??= new AdvertisingConfig();
                    config.Store ??= new StoreConfig();
                    config.Advertising.RefreshSeconds = Math.Clamp(config.Advertising.RefreshSeconds, 30, 3600);
                    if (string.IsNullOrWhiteSpace(config.Advertising.BannerSize))
                    {
                        config.Advertising.BannerSize = "728x90";
                    }

                    return config;
                }
            }
        }
        catch (Exception)
        {
            // Missing or malformed configuration falls back to safe defaults (no live ads, no Store ID).
        }

        return new AppConfig();
    }
}
