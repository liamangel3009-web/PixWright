using PixWright.Core.Models;

namespace PixWright.Core.Imaging;

/// <summary>
/// Heuristic estimates shown in the queue before processing. Estimates are always
/// replaced by the real output file size once an image has been processed.
/// </summary>
public static class SizeEstimator
{
    public static long Estimate(
        long originalBytes,
        int originalWidth,
        int originalHeight,
        int targetWidth,
        int targetHeight,
        ImageFormat outputFormat,
        int quality)
    {
        if (originalWidth <= 0 || originalHeight <= 0 || targetWidth <= 0 || targetHeight <= 0)
        {
            return Math.Max(512, originalBytes);
        }

        if (outputFormat == ImageFormat.Bmp)
        {
            int stride = (targetWidth * 3 + 3) & ~3;
            return 54L + (long)stride * targetHeight;
        }

        double pixelRatio = ((double)targetWidth * targetHeight) / ((double)originalWidth * originalHeight);
        double q = Math.Clamp(quality, 1, 100) / 100.0;
        double targetPixels = (double)targetWidth * targetHeight;

        double estimated;
        switch (outputFormat)
        {
            case ImageFormat.Jpg:
            {
                double bpp = 0.08 + 0.42 * Math.Pow(q, 1.7);
                estimated = targetPixels * bpp;
                break;
            }
            case ImageFormat.Webp:
            {
                double bpp = 0.035 + 0.30 * Math.Pow(q, 1.7);
                estimated = targetPixels * bpp;
                break;
            }
            case ImageFormat.Png:
            {
                // Lossless: closer to original bytes when staying in PNG, otherwise a typical PNG density.
                double typicalBpp = 1.65;
                double fromOriginal = originalBytes * pixelRatio;
                double typical = targetPixels * typicalBpp;
                estimated = fromOriginal > 0 ? Math.Min(fromOriginal * 1.05, typical) : typical;
                break;
            }
            default:
                estimated = originalBytes * pixelRatio;
                break;
        }

        return Math.Max(512, (long)Math.Round(estimated));
    }
}
