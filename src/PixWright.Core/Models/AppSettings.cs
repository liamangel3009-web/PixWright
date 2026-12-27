namespace PixWright.Core.Models;

public enum ThemeMode
{
    Light,
    Dark
}

public enum AdConsentStatus
{
    Unknown,
    Granted,
    Denied
}

public enum DefaultResizeBehavior
{
    Original,
    Hd,
    FullHd,
    Uhd,
    Custom
}

public sealed class AppSettings
{
    public int SchemaVersion { get; set; } = 1;
    public string Language { get; set; } = "en-US";
    public ThemeMode Theme { get; set; } = ThemeMode.Light;
    public string OutputFolder { get; set; } = string.Empty;
    public ImageFormat DefaultFormat { get; set; } = ImageFormat.Jpg;
    public int DefaultQuality { get; set; } = 80;
    public DefaultResizeBehavior DefaultResize { get; set; } = DefaultResizeBehavior.Original;
    public bool ResizeEnabled { get; set; } = false;
    public ResizeMode ResizeMode { get; set; } = ResizeMode.Preset;
    public ResizePreset ResizePreset { get; set; } = ResizePreset.FullHd;
    public int? TargetWidth { get; set; }
    public int? TargetHeight { get; set; }
    public double ScalePercent { get; set; } = 100;
    public bool PreserveAspectRatio { get; set; } = true;
    public bool AllowUpscaling { get; set; } = false;
    public string BackgroundHex { get; set; } = "#FFFFFF";

    public AdConsentStatus AdConsent { get; set; } = AdConsentStatus.Unknown;
    public string? AdConsentTimestampUtc { get; set; }
    public string? AdConsentRegion { get; set; }

    /// <summary>False by default. Never scans subfolders unless the user explicitly asks for it.</summary>
    public bool IncludeSubfoldersOnAddFolder { get; set; } = false;

    /// <summary>Only honoured by Debug builds compiled with DEV_TEST_MODE.</summary>
    public bool DevelopmentSimulationEnabled { get; set; } = false;

    public AppSettings Clone() => (AppSettings)MemberwiseClone();

    public void Normalize()
    {
        if (string.IsNullOrWhiteSpace(Language))
        {
            Language = "en-US";
        }

        if (!Enum.IsDefined(Theme))
        {
            Theme = ThemeMode.Light;
        }

        if (!Enum.IsDefined(DefaultFormat))
        {
            DefaultFormat = ImageFormat.Jpg;
        }

        if (!Enum.IsDefined(DefaultResize))
        {
            DefaultResize = DefaultResizeBehavior.Original;
        }

        if (!Enum.IsDefined(ResizeMode))
        {
            ResizeMode = ResizeMode.Preset;
        }

        if (!Enum.IsDefined(ResizePreset))
        {
            ResizePreset = ResizePreset.FullHd;
        }

        if (TargetWidth is <= 0)
        {
            TargetWidth = null;
        }

        if (TargetHeight is <= 0)
        {
            TargetHeight = null;
        }

        if (double.IsNaN(ScalePercent) || double.IsInfinity(ScalePercent) || ScalePercent <= 0)
        {
            ScalePercent = 100;
        }

        ScalePercent = Math.Clamp(ScalePercent, 1, 1000);
        TargetWidth = TargetWidth is null ? null : Math.Clamp(TargetWidth.Value, 1, ImageProcessingOptions.MaxDimension);
        TargetHeight = TargetHeight is null ? null : Math.Clamp(TargetHeight.Value, 1, ImageProcessingOptions.MaxDimension);

        if (ResizeMode == ResizeMode.None)
        {
            ResizeMode = ResizeMode.Preset;
        }

        if (!Enum.IsDefined(AdConsent))
        {
            AdConsent = AdConsentStatus.Unknown;
        }

        DefaultQuality = Math.Clamp(DefaultQuality, 1, 100);

        if (string.IsNullOrWhiteSpace(OutputFolder))
        {
            OutputFolder = AppPaths.DefaultOutputFolder;
        }

        if (!IsValidHexColor(BackgroundHex))
        {
            BackgroundHex = "#FFFFFF";
        }
    }

    public static bool IsValidHexColor(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length != 7 || value[0] != '#')
        {
            return false;
        }

        for (int i = 1; i < 7; i++)
        {
            if (!Uri.IsHexDigit(value[i]))
            {
                return false;
            }
        }

        return true;
    }
}
