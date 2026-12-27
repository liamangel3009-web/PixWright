namespace PixWright.Core.Models;

public enum ImageFormat
{
    Jpg,
    Png,
    Webp,
    Bmp
}

public static class ImageFormatExtensions
{
    public static readonly ImageFormat[] All = [ImageFormat.Jpg, ImageFormat.Png, ImageFormat.Webp, ImageFormat.Bmp];

    public static string Extension(this ImageFormat format) => format switch
    {
        ImageFormat.Jpg => ".jpg",
        ImageFormat.Png => ".png",
        ImageFormat.Webp => ".webp",
        ImageFormat.Bmp => ".bmp",
        _ => ".jpg"
    };

    public static string DisplayName(this ImageFormat format) => format switch
    {
        ImageFormat.Jpg => "JPG",
        ImageFormat.Png => "PNG",
        ImageFormat.Webp => "WebP",
        ImageFormat.Bmp => "BMP",
        _ => "JPG"
    };

    public static string Description(this ImageFormat format) => format switch
    {
        ImageFormat.Jpg => "Small, universal photos. No transparency.",
        ImageFormat.Png => "Lossless quality with transparency.",
        ImageFormat.Webp => "Best balance of quality and size.",
        ImageFormat.Bmp => "Uncompressed bitmap. Large files.",
        _ => string.Empty
    };

    public static bool SupportsTransparency(this ImageFormat format) =>
        format is ImageFormat.Png or ImageFormat.Webp;

    public static bool IsSupportedExtension(string path)
    {
        var ext = Path.GetExtension(path);
        return ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".png", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".webp", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".bmp", StringComparison.OrdinalIgnoreCase);
    }

    public static bool TryFromExtension(string path, out ImageFormat format)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        switch (ext)
        {
            case ".jpg":
            case ".jpeg":
                format = ImageFormat.Jpg;
                return true;
            case ".png":
                format = ImageFormat.Png;
                return true;
            case ".webp":
                format = ImageFormat.Webp;
                return true;
            case ".bmp":
                format = ImageFormat.Bmp;
                return true;
            default:
                format = ImageFormat.Jpg;
                return false;
        }
    }

    public static string ToParseableString(this ImageFormat format) => format.ToString();

    public static bool TryParseFormat(string? value, out ImageFormat format)
    {
        if (Enum.TryParse<ImageFormat>(value, ignoreCase: true, out format) && Enum.IsDefined(format))
        {
            return true;
        }

        format = ImageFormat.Jpg;
        return false;
    }
}
