using SkiaSharp;
using PixWright.Core.Models;

namespace PixWright.Core.Imaging;

internal sealed class LoadedImage : IDisposable
{
    public required SKBitmap Bitmap { get; init; }
    public required ImageFormat SourceFormat { get; init; }
    public required int OriginalWidth { get; init; }
    public required int OriginalHeight { get; init; }
    public required bool OrientationApplied { get; init; }

    public void Dispose() => Bitmap.Dispose();
}

internal static class SkiaImageLoader
{
    public static ImageFormat? MapFormat(SKEncodedImageFormat format) => format switch
    {
        SKEncodedImageFormat.Jpeg => ImageFormat.Jpg,
        SKEncodedImageFormat.Png => ImageFormat.Png,
        SKEncodedImageFormat.Webp => ImageFormat.Webp,
        SKEncodedImageFormat.Bmp => ImageFormat.Bmp,
        _ => null
    };

    public static LoadedImage Load(string inputPath)
    {
        byte[] fileBytes;
        try
        {
            fileBytes = File.ReadAllBytes(inputPath);
        }
        catch (FileNotFoundException)
        {
            throw new ImageProcessingException("The file could not be found. It may have been moved or deleted.");
        }
        catch (DirectoryNotFoundException)
        {
            throw new ImageProcessingException("The file could not be found. It may have been moved or deleted.");
        }
        catch (UnauthorizedAccessException)
        {
            throw new ImageProcessingException("PixWright does not have permission to read this file.");
        }
        catch (IOException ex)
        {
            throw new ImageProcessingException("The file could not be read: " + ex.Message, ex);
        }

        if (fileBytes.Length == 0)
        {
            throw new ImageProcessingException("The file is empty and cannot be read as an image.");
        }

        using var memoryStream = new SKMemoryStream(fileBytes);
        SKCodec? codec;
        try
        {
            codec = SKCodec.Create(memoryStream);
        }
        catch (Exception ex)
        {
            throw new ImageProcessingException("The file is not a valid image or is corrupt.", ex);
        }

        if (codec == null)
        {
            throw new ImageProcessingException("The file is not a valid image or is corrupt.");
        }

        using (codec)
        {
            var actualFormat = MapFormat(codec.EncodedFormat);
            if (actualFormat == null)
            {
                throw new ImageProcessingException("Unsupported image format. PixWright supports JPG, PNG, WebP and BMP.");
            }

            var info = codec.Info;
            if (info.Width <= 0 || info.Height <= 0)
            {
                throw new ImageProcessingException("The image has invalid dimensions.");
            }

            if (info.Width > 65535 || info.Height > 65535)
            {
                throw new ImageProcessingException("The image dimensions are too large to process safely.");
            }

            SKEncodedOrigin origin = codec.EncodedOrigin;
            SKBitmap decoded = DecodeBitmap(codec, info);

            bool applied = origin != SKEncodedOrigin.TopLeft;
            SKBitmap finalBitmap = applied ? ApplyOrientation(decoded, origin) : decoded;
            if (applied)
            {
                decoded.Dispose();
            }

            return new LoadedImage
            {
                Bitmap = finalBitmap,
                SourceFormat = actualFormat.Value,
                OriginalWidth = finalBitmap.Width,
                OriginalHeight = finalBitmap.Height,
                OrientationApplied = applied
            };
        }
    }

    private static SKBitmap DecodeBitmap(SKCodec codec, SKImageInfo sourceInfo)
    {
        SKAlphaType alpha = sourceInfo.AlphaType == SKAlphaType.Opaque ? SKAlphaType.Opaque : SKAlphaType.Premul;

        // Prefer BGRA8888; fall back to native RGBA8888 if a codec cannot convert directly.
        foreach (var colorType in new[] { SKColorType.Bgra8888, SKColorType.Rgba8888 })
        {
            var decodeInfo = new SKImageInfo(sourceInfo.Width, sourceInfo.Height, colorType, alpha);
            var bitmap = new SKBitmap(decodeInfo);
            SKCodecResult result;
            try
            {
                result = codec.GetPixels(decodeInfo, bitmap.GetPixels());
            }
            catch (Exception ex)
            {
                bitmap.Dispose();
                throw new ImageProcessingException("The image could not be decoded. It may be corrupt or incomplete.", ex);
            }

            if (result == SKCodecResult.Success)
            {
                if (colorType == SKColorType.Bgra8888)
                {
                    return bitmap;
                }

                SKBitmap? converted = bitmap.Copy(SKColorType.Bgra8888);
                bitmap.Dispose();
                if (converted == null)
                {
                    throw new ImageProcessingException("The image could not be decoded. It may be corrupt or incomplete.");
                }

                return converted;
            }

            bitmap.Dispose();
            // Try the next color type; if all attempts fail, a clear error is thrown below.
        }

        throw new ImageProcessingException("The image could not be decoded. It may be corrupt or incomplete.");
    }

    private static SKBitmap ApplyOrientation(SKBitmap source, SKEncodedOrigin origin)
    {
        int w = source.Width;
        int h = source.Height;
        bool swap = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;

        int destW = swap ? h : w;
        int destH = swap ? w : h;

        var matrix = origin switch
        {
            // Mirror horizontally
            SKEncodedOrigin.TopRight => new SKMatrix { ScaleX = -1, SkewX = 0, TransX = w, SkewY = 0, ScaleY = 1, TransY = 0, Persp2 = 1 },
            // Rotate 180°
            SKEncodedOrigin.BottomRight => new SKMatrix { ScaleX = -1, SkewX = 0, TransX = w, SkewY = 0, ScaleY = -1, TransY = h, Persp2 = 1 },
            // Mirror vertically
            SKEncodedOrigin.BottomLeft => new SKMatrix { ScaleX = 1, SkewX = 0, TransX = 0, SkewY = 0, ScaleY = -1, TransY = h, Persp2 = 1 },
            // Transpose: (x, y) -> (y, x)
            SKEncodedOrigin.LeftTop => new SKMatrix { ScaleX = 0, SkewX = 1, TransX = 0, SkewY = 1, ScaleY = 0, TransY = 0, Persp2 = 1 },
            // Rotate 90° clockwise: (x, y) -> (h - y, x)
            SKEncodedOrigin.RightTop => new SKMatrix { ScaleX = 0, SkewX = -1, TransX = h, SkewY = 1, ScaleY = 0, TransY = 0, Persp2 = 1 },
            // Transverse: (x, y) -> (h - y, w - x)
            SKEncodedOrigin.RightBottom => new SKMatrix { ScaleX = 0, SkewX = -1, TransX = h, SkewY = -1, ScaleY = 0, TransY = w, Persp2 = 1 },
            // Rotate 270° clockwise (90° counter-clockwise): (x, y) -> (y, w - x)
            SKEncodedOrigin.LeftBottom => new SKMatrix { ScaleX = 0, SkewX = 1, TransX = 0, SkewY = -1, ScaleY = 0, TransY = w, Persp2 = 1 },
            _ => SKMatrix.Identity
        };

        var dest = new SKBitmap(new SKImageInfo(destW, destH, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(dest);
        canvas.Clear(SKColors.Transparent);
        canvas.Concat(in matrix);
        using var image = SKImage.FromBitmap(source);
        using var paint = new SKPaint { IsAntialias = false };
        canvas.DrawImage(image, 0, 0, paint);
        canvas.Flush();
        return dest;
    }
}
