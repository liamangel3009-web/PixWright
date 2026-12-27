using System.Globalization;
using PixWright.Core.Imaging;

namespace PixWright.Core.Models;

public enum ResizeMode
{
    None,
    Dimensions,
    Percentage,
    Preset
}

public enum ResizePreset
{
    Email,
    Website,
    SocialMedia,
    Hd,
    FullHd,
    Uhd
}

public sealed record ResizePresetInfo(ResizePreset Preset, string Key, string Title, int MaxWidth, int MaxHeight, string Description);

public static class ResizePresets
{
    public static readonly IReadOnlyList<ResizePresetInfo> All =
    [
        new(ResizePreset.Email, "Email", "Email", 1280, 1280, "Fits within 1280 × 1280 px"),
        new(ResizePreset.Website, "Website", "Website", 1920, 1920, "Fits within 1920 × 1920 px"),
        new(ResizePreset.SocialMedia, "SocialMedia", "Social Media", 1080, 1080, "Fits within 1080 × 1080 px"),
        new(ResizePreset.Hd, "Hd", "HD", 1280, 720, "Fits within 1280 × 720 px"),
        new(ResizePreset.FullHd, "FullHd", "Full HD", 1920, 1080, "Fits within 1920 × 1080 px"),
        new(ResizePreset.Uhd, "Uhd", "4K", 3840, 2160, "Fits within 3840 × 2160 px")
    ];

    public static ResizePresetInfo Get(ResizePreset preset) =>
        All.First(p => p.Preset == preset);

    public static bool TryFromKey(string? key, out ResizePreset preset)
    {
        var match = All.FirstOrDefault(p => string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase));
        if (match != null)
        {
            preset = match.Preset;
            return true;
        }

        preset = ResizePreset.FullHd;
        return false;
    }
}

public sealed record ImageProcessingOptions
{
    public const int MinDimension = 1;
    public const int MaxDimension = 20000;

    public ImageFormat OutputFormat { get; init; } = ImageFormat.Jpg;
    public int Quality { get; init; } = 80;

    public ResizeMode ResizeMode { get; init; } = ResizeMode.None;
    public int? TargetWidth { get; init; }
    public int? TargetHeight { get; init; }
    public double ScalePercent { get; init; } = 100;
    public ResizePreset Preset { get; init; } = ResizePreset.FullHd;

    public bool PreserveAspectRatio { get; init; } = true;
    public bool AllowUpscaling { get; init; } = false;

    /// <summary>Opaque background colour (RRGGBB) used when flattening transparency for JPG/BMP.</summary>
    public string BackgroundHex { get; init; } = "#FFFFFF";
}

public sealed record SizeCalculation(int Width, int Height, bool WasUpscaleRequested);

public static class ResizeCalculator
{
    public static (int Width, int Height) Compute(int originalWidth, int originalHeight, ImageProcessingOptions options)
    {
        if (originalWidth <= 0 || originalHeight <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(originalWidth), "Image dimensions must be positive.");
        }

        int width = originalWidth;
        int height = originalHeight;

        switch (options.ResizeMode)
        {
            case ResizeMode.None:
                return (originalWidth, originalHeight);

            case ResizeMode.Preset:
            {
                var preset = ResizePresets.Get(options.Preset);
                double scale = Math.Min((double)preset.MaxWidth / originalWidth, (double)preset.MaxHeight / originalHeight);
                if (!options.AllowUpscaling)
                {
                    scale = Math.Min(scale, 1.0);
                }

                width = Math.Max(1, (int)Math.Round(originalWidth * scale, MidpointRounding.AwayFromZero));
                height = Math.Max(1, (int)Math.Round(originalHeight * scale, MidpointRounding.AwayFromZero));
                ClampToPresetBounds(ref width, ref height, preset.MaxWidth, preset.MaxHeight, originalWidth, originalHeight);
                break;
            }

            case ResizeMode.Percentage:
            {
                double percent = options.ScalePercent;
                if (double.IsNaN(percent) || double.IsInfinity(percent) || percent <= 0)
                {
                    throw new ImageProcessingException("Resize percentage must be greater than 0%.");
                }

                double factor = percent / 100.0;
                if (!options.AllowUpscaling)
                {
                    factor = Math.Min(factor, 1.0);
                }

                width = Math.Max(1, (int)Math.Round(originalWidth * factor, MidpointRounding.AwayFromZero));
                height = Math.Max(1, (int)Math.Round(originalHeight * factor, MidpointRounding.AwayFromZero));
                break;
            }

            case ResizeMode.Dimensions:
            {
                int? reqW = options.TargetWidth;
                int? reqH = options.TargetHeight;
                if (reqW is null or <= 0 && reqH is null or <= 0)
                {
                    throw new ImageProcessingException("Enter a width or height for resizing.");
                }

                ValidateDimension(reqW);
                ValidateDimension(reqH);

                if (options.PreserveAspectRatio)
                {
                    double scale;
                    if (reqW.HasValue && reqH.HasValue)
                    {
                        scale = Math.Min((double)reqW.Value / originalWidth, (double)reqH.Value / originalHeight);
                    }
                    else if (reqW.HasValue)
                    {
                        scale = (double)reqW.Value / originalWidth;
                    }
                    else
                    {
                        scale = (double)reqH!.Value / originalHeight;
                    }

                    if (!options.AllowUpscaling)
                    {
                        scale = Math.Min(scale, 1.0);
                    }

                    width = Math.Max(1, (int)Math.Round(originalWidth * scale, MidpointRounding.AwayFromZero));
                    height = Math.Max(1, (int)Math.Round(originalHeight * scale, MidpointRounding.AwayFromZero));
                }
                else
                {
                    width = reqW ?? originalWidth;
                    height = reqH ?? originalHeight;
                    if (!options.AllowUpscaling)
                    {
                        width = Math.Min(width, originalWidth);
                        height = Math.Min(height, originalHeight);
                    }
                }
                break;
            }

            default:
                throw new ImageProcessingException("Unsupported resize mode.");
        }

        if (width > ImageProcessingOptions.MaxDimension || height > ImageProcessingOptions.MaxDimension)
        {
            string max = ImageProcessingOptions.MaxDimension.ToString("N0", CultureInfo.InvariantCulture);
            throw new ImageProcessingException($"Requested dimensions are too large. The maximum is {max} pixels per side.");
        }

        return (Math.Max(1, width), Math.Max(1, height));
    }

    private static void ValidateDimension(int? value)
    {
        if (value is null)
        {
            return;
        }

        if (value.Value <= 0)
        {
            throw new ImageProcessingException("Width and height must be greater than zero.");
        }

        if (value.Value > ImageProcessingOptions.MaxDimension)
        {
            string max = ImageProcessingOptions.MaxDimension.ToString("N0", CultureInfo.InvariantCulture);
            throw new ImageProcessingException($"Dimensions cannot exceed {max} pixels per side.");
        }
    }

    private static void ClampToPresetBounds(ref int width, ref int height, int maxW, int maxH, int origW, int origH)
    {
        // Rounding can push a dimension one pixel past the box on exact-fit aspects.
        if (width > maxW || height > maxH)
        {
            double scale = Math.Min((double)maxW / width, (double)maxH / height);
            width = Math.Max(1, (int)Math.Floor(width * scale));
            height = Math.Max(1, (int)Math.Floor(height * scale));
        }
    }
}
