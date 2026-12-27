using System.Diagnostics;
using System.Runtime.InteropServices;
using PixWright.Core.Models;
using SkiaSharp;

namespace PixWright.Core.Imaging;

public interface IImageProcessor
{
    ImageProcessingResult Process(
        string inputPath,
        string outputDirectory,
        ImageProcessingOptions options,
        ISet<string> reservedOutputPaths,
        CancellationToken cancellationToken,
        IProgress<double>? progress = null);
}

public sealed class SkiaImageProcessor : IImageProcessor
{
    private const int BufferSize = 1 << 16;

    public static SKColor ParseColor(string? hex)
    {
        if (!AppSettings.IsValidHexColor(hex))
        {
            return SKColors.White;
        }

        string value = hex!;
        byte r = Convert.ToByte(value.Substring(1, 2), 16);
        byte g = Convert.ToByte(value.Substring(3, 2), 16);
        byte b = Convert.ToByte(value.Substring(5, 2), 16);
        return new SKColor(r, g, b, 255);
    }

    public ImageProcessingResult Process(
        string inputPath,
        string outputDirectory,
        ImageProcessingOptions options,
        ISet<string> reservedOutputPaths,
        CancellationToken cancellationToken,
        IProgress<double>? progress = null)
    {
        var stopwatch = Stopwatch.StartNew();
        cancellationToken.ThrowIfCancellationRequested();

        int quality = Math.Clamp(options.Quality, 1, 100);
        string backgroundHex = AppSettings.IsValidHexColor(options.BackgroundHex) ? options.BackgroundHex : "#FFFFFF";

        progress?.Report(0.03);
        using LoadedImage loaded = SkiaImageLoader.Load(inputPath);

        int originalWidth = loaded.OriginalWidth;
        int originalHeight = loaded.OriginalHeight;
        progress?.Report(0.25);
        cancellationToken.ThrowIfCancellationRequested();

        var (targetWidth, targetHeight) = ResizeCalculator.Compute(originalWidth, originalHeight, options);
        bool wasResized = targetWidth != originalWidth || targetHeight != originalHeight;
        bool wasUpscaled = targetWidth > originalWidth || targetHeight > originalHeight;
        cancellationToken.ThrowIfCancellationRequested();

        SKBitmap working = loaded.Bitmap;
        SKBitmap? resizedBitmap = null;
        SKBitmap? flattenedBitmap = null;

        try
        {
            if (wasResized)
            {
                var targetInfo = new SKImageInfo(targetWidth, targetHeight, SKColorType.Bgra8888, SKAlphaType.Premul);
                resizedBitmap = working.Resize(targetInfo, new SKSamplingOptions(SKCubicResampler.Mitchell));
                if (resizedBitmap == null)
                {
                    throw new ImageProcessingException("The image could not be resized. It may be too large for available memory.");
                }

                working = resizedBitmap;
            }

            progress?.Report(0.52);
            cancellationToken.ThrowIfCancellationRequested();

            if (!options.OutputFormat.SupportsTransparency())
            {
                flattenedBitmap = FlattenOntoBackground(working, ParseColor(backgroundHex));
                working = flattenedBitmap;
            }

            progress?.Report(0.68);
            cancellationToken.ThrowIfCancellationRequested();

            string fullOutputDirectory = Path.GetFullPath(outputDirectory);
            try
            {
                Directory.CreateDirectory(fullOutputDirectory);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or NotSupportedException)
            {
                throw new ImageProcessingException("The output folder could not be created. Choose a different output folder.", ex);
            }

            string outputPath = OutputPathResolver.Resolve(inputPath, options.OutputFormat, fullOutputDirectory, reservedOutputPaths);
            string tempPath = Path.Combine(fullOutputDirectory, ".pixwright-" + Guid.NewGuid().ToString("N") + ".tmp");

            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                using (var stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, BufferSize))
                {
                    Encode(working, options.OutputFormat, quality, stream);
                    stream.Flush(flushToDisk: true);
                }

                progress?.Report(0.92);
                cancellationToken.ThrowIfCancellationRequested();

                long outputSize = new FileInfo(tempPath).Length;
                if (outputSize <= 0)
                {
                    throw new ImageProcessingException("The image encoder did not produce any output.");
                }

                try
                {
                    File.Move(tempPath, outputPath);
                }
                catch (IOException)
                {
                    // An external process created the target between resolution and move; pick a new safe name.
                    if (!File.Exists(tempPath))
                    {
                        throw;
                    }

                    string retryPath = OutputPathResolver.Resolve(inputPath, options.OutputFormat, fullOutputDirectory, reservedOutputPaths);
                    File.Move(tempPath, retryPath);
                    outputPath = retryPath;
                }

                stopwatch.Stop();
                progress?.Report(1.0);

                return new ImageProcessingResult(
                    InputPath: Path.GetFullPath(inputPath),
                    OutputPath: outputPath,
                    OutputFileName: Path.GetFileName(outputPath),
                    InputFormat: loaded.SourceFormat,
                    OutputFormat: options.OutputFormat,
                    OriginalSizeBytes: new FileInfo(inputPath).Length,
                    OutputSizeBytes: new FileInfo(outputPath).Length,
                    OriginalWidth: originalWidth,
                    OriginalHeight: originalHeight,
                    OutputWidth: targetWidth,
                    OutputHeight: targetHeight,
                    Quality: quality,
                    WasResized: wasResized,
                    WasUpscaled: wasUpscaled,
                    Duration: stopwatch.Elapsed);
            }
            catch (ImageProcessingException)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (UnauthorizedAccessException ex)
            {
                throw new ImageProcessingException("PixWright cannot write to the output folder. Choose a different folder.", ex);
            }
            catch (DirectoryNotFoundException ex)
            {
                throw new ImageProcessingException("The output folder could not be found. Choose a different output folder.", ex);
            }
            catch (IOException ex)
            {
                throw new ImageProcessingException("The output file could not be saved: " + ex.Message, ex);
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    try
                    {
                        File.Delete(tempPath);
                    }
                    catch
                    {
                        // Best-effort cleanup of an incomplete temporary file.
                    }
                }
            }
        }
        finally
        {
            flattenedBitmap?.Dispose();
            resizedBitmap?.Dispose();
        }
    }

    private static SKBitmap FlattenOntoBackground(SKBitmap source, SKColor background)
    {
        var info = new SKImageInfo(source.Width, source.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        var dest = new SKBitmap(info);
        using var canvas = new SKCanvas(dest);
        canvas.Clear(new SKColor(background.Red, background.Green, background.Blue, 255));
        using var image = SKImage.FromBitmap(source);
        using var paint = new SKPaint { IsAntialias = false };
        canvas.DrawImage(image, 0, 0, paint);
        canvas.Flush();
        return dest;
    }

    private static void Encode(SKBitmap bitmap, ImageFormat format, int quality, Stream output)
    {
        if (format == ImageFormat.Bmp)
        {
            WriteBmp(bitmap, output);
            return;
        }

        using var image = SKImage.FromBitmap(bitmap);
        SKEncodedImageFormat skFormat = format switch
        {
            ImageFormat.Jpg => SKEncodedImageFormat.Jpeg,
            ImageFormat.Png => SKEncodedImageFormat.Png,
            ImageFormat.Webp => SKEncodedImageFormat.Webp,
            _ => throw new ImageProcessingException("Unsupported output format.")
        };

        int encoderQuality = format == ImageFormat.Png ? 100 : quality;
        using var data = image.Encode(skFormat, encoderQuality);
        if (data == null || data.Size == 0)
        {
            throw new ImageProcessingException($"The {format.DisplayName()} encoder failed to produce an output image.");
        }

        data.SaveTo(output);
    }

    private static void WriteBmp(SKBitmap bitmap, Stream output)
    {
        SKBitmap? converted = null;
        SKBitmap source = bitmap;
        if (bitmap.ColorType != SKColorType.Bgra8888)
        {
            converted = bitmap.Copy(SKColorType.Bgra8888);
            if (converted == null)
            {
                throw new ImageProcessingException("The bitmap could not be converted for BMP output.");
            }

            source = converted;
        }

        try
        {
            int width = source.Width;
            int height = source.Height;
            int rowStride = (width * 3 + 3) & ~3;
            long imageSize = (long)rowStride * height;
            long fileSize = 54 + imageSize;
            if (fileSize > uint.MaxValue)
            {
                throw new ImageProcessingException("The image is too large to save as BMP. Try JPG, PNG or WebP instead.");
            }

            using var writer = new BinaryWriter(output, System.Text.Encoding.ASCII, leaveOpen: true);
            writer.Write((byte)'B');
            writer.Write((byte)'M');
            writer.Write((uint)fileSize);
            writer.Write((ushort)0);
            writer.Write((ushort)0);
            writer.Write((uint)54);

            writer.Write((uint)40);
            writer.Write(width);
            writer.Write(height);
            writer.Write((ushort)1);
            writer.Write((ushort)24);
            writer.Write((uint)0);
            writer.Write((uint)imageSize);
            writer.Write(2835);
            writer.Write(2835);
            writer.Write((uint)0);
            writer.Write((uint)0);

            using var pixmap = source.PeekPixels();
            if (pixmap == null)
            {
                throw new ImageProcessingException("The pixel data could not be read for BMP output.");
            }

            IntPtr pixels = pixmap.GetPixels();
            int sourceRowBytes = pixmap.RowBytes;
            byte[] sourceRow = new byte[width * 4];
            byte[] destRow = new byte[rowStride];

            for (int y = height - 1; y >= 0; y--)
            {
                Marshal.Copy(pixels + y * sourceRowBytes, sourceRow, 0, width * 4);
                Array.Clear(destRow, 0, destRow.Length);
                for (int x = 0; x < width; x++)
                {
                    int s = x * 4;
                    int d = x * 3;
                    // Source is BGRA; 24-bit BMP stores B, G, R.
                    destRow[d] = sourceRow[s];
                    destRow[d + 1] = sourceRow[s + 1];
                    destRow[d + 2] = sourceRow[s + 2];
                }

                writer.Write(destRow, 0, rowStride);
            }
        }
        finally
        {
            converted?.Dispose();
        }
    }
}
