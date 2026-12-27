using PixWright.Core.Models;

namespace PixWright.Core;

public static class AppPaths
{
    public const string ProductName = "PixWright";
    public const string ProductVersion = "1.0.0";
    public const string Subtitle = "Image Converter & Compressor";

    public static string DataDirectory
    {
        get
        {
            var overrideDir = Environment.GetEnvironmentVariable("PIXWRIGHT_DATA_DIR");
            if (!string.IsNullOrWhiteSpace(overrideDir))
            {
                return Path.GetFullPath(overrideDir);
            }

            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                ProductName);
        }
    }

    public static string SettingsFile => Path.Combine(DataDirectory, "settings.json");
    public static string LogsDirectory => Path.Combine(DataDirectory, "logs");
    public static string WebViewDataDirectory => Path.Combine(DataDirectory, "WebView2");
    public static string DevEntitlementFile => Path.Combine(DataDirectory, "dev-simulated-entitlement.json");

    public static string ConfigFile
    {
        get
        {
            var overridePath = Environment.GetEnvironmentVariable("PIXWRIGHT_CONFIG_PATH");
            if (!string.IsNullOrWhiteSpace(overridePath))
            {
                return Path.GetFullPath(overridePath);
            }

            return Path.Combine(AppContext.BaseDirectory, "pixwright.config.json");
        }
    }

    public static string DefaultOutputFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "PixWright Output");

    public static string PrivacyPolicyFile => Path.Combine(AppContext.BaseDirectory, "PrivacyPolicy.html");
    public static string ThirdPartyNoticesFile => Path.Combine(AppContext.BaseDirectory, "ThirdPartyNotices.txt");

    public static void EnsureDataDirectory()
    {
        Directory.CreateDirectory(DataDirectory);
    }
}
