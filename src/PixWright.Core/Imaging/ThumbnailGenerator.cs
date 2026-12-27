using SkiaSharp;

namespace PixWright.Core.Imaging;

public static class ThumbnailGenerator
{
    /// <summary>Returns a small PNG thumbnail (containing alpha) or null if the file cannot be decoded.</summary>
    public static byte[]? TryCreateThumbnailPng(string path, int maxSize = 160, CancellationToken cancellationToken = default)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var loaded = SkiaImageLoader.Load(path);
            var source = loaded.Bitmap;

            int width = source.Width;
            int height = source.Height;
            double scale = Math.Min((double)maxSize / width, (double)maxSize / height);
            scale = Math.Min(scale, 1.0);
            int tw = Math.Max(1, (int)Math.Round(width * scale));
            int th = Math.Max(1, (int)Math.Round(height * scale));

            cancellationToken.ThrowIfCancellationRequested();
            SKBitmap? resized = null;
            SKBitmap thumb = source;
            if (tw != width || th != height)
            {
                var info = new SKImageInfo(tw, th, SKColorType.Bgra8888, SKAlphaType.Premul);
                resized = source.Resize(info, new SKSamplingOptions(SKCubicResampler.Mitchell));
                if (resized == null)
                {
                    return null;
                }

                thumb = resized;
            }

            try
            {
                using var image = SKImage.FromBitmap(thumb);
                using var data = image.Encode(SKEncodedImageFormat.Png, 100);
                return data?.ToArray();
            }
            finally
            {
                resized?.Dispose();
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }
}
