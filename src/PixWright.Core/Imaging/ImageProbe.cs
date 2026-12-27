using SkiaSharp;
using PixWright.Core.Models;

namespace PixWright.Core.Imaging;

public static class ImageProbe
{
    public static ImageProbeResult Probe(string path)
    {
        ImageFormat? extensionFormat = ImageFormatExtensions.TryFromExtension(path, out var extFmt) ? extFmt : null;
        long fileSize = 0;

        try
        {
            if (!File.Exists(path))
            {
                return new ImageProbeResult(false, 0, 0, null, extensionFormat, 0, "The file no longer exists.");
            }

            fileSize = new FileInfo(path).Length;
            if (fileSize == 0)
            {
                return new ImageProbeResult(false, 0, 0, null, extensionFormat, 0, "The file is empty and cannot be read as an image.");
            }

            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var codec = SKCodec.Create(stream);
            if (codec == null)
            {
                return new ImageProbeResult(false, 0, 0, null, extensionFormat, fileSize, "Not a valid image file or the file is corrupt.");
            }

            var actual = SkiaImageLoader.MapFormat(codec.EncodedFormat);
            if (actual == null)
            {
                return new ImageProbeResult(false, 0, 0, null, extensionFormat, fileSize,
                    "Unsupported image format. PixWright supports JPG, PNG, WebP and BMP.");
            }

            var info = codec.Info;
            if (info.Width <= 0 || info.Height <= 0)
            {
                return new ImageProbeResult(false, 0, 0, actual, extensionFormat, fileSize, "The image has invalid dimensions.");
            }

            // Report dimensions as the user sees them, after EXIF orientation (rotations 5–8 swap width/height).
            bool swapAxes = codec.EncodedOrigin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
                or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
            int displayWidth = swapAxes ? info.Height : info.Width;
            int displayHeight = swapAxes ? info.Width : info.Height;

            return new ImageProbeResult(true, displayWidth, displayHeight, actual, extensionFormat, fileSize, null);
        }
        catch (UnauthorizedAccessException)
        {
            return new ImageProbeResult(false, 0, 0, null, extensionFormat, fileSize, "PixWright does not have permission to read this file.");
        }
        catch (IOException ex)
        {
            return new ImageProbeResult(false, 0, 0, null, extensionFormat, fileSize, "The file could not be read: " + ex.Message);
        }
        catch (Exception)
        {
            return new ImageProbeResult(false, 0, 0, null, extensionFormat, fileSize, "Not a valid image file or the file is corrupt.");
        }
    }
}
