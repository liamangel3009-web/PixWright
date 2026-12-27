using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using PixWright.Core.Models;
using SkiaSharp;
using Xunit;

namespace PixWright.Tests;

internal static class TestImageFactory
{
    static TestImageFactory()
    {
        Directory.CreateDirectory(Path.GetTempPath());
    }

    public static byte[] Sha256(string path) => SHA256.HashData(File.ReadAllBytes(path));

    public static string CreateSample(string directory, string fileName, ImageFormat format, int width = 640, int height = 480, int quality = 92)
    {
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, fileName);
        using var bitmap = CreatePatternBitmap(width, height);
        SaveBitmap(bitmap, path, format, quality);
        return path;
    }

    public static SKBitmap CreatePatternBitmap(int width, int height, int seed = 7)
    {
        var info = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
        var bitmap = new SKBitmap(info);
        using var canvas = new SKCanvas(bitmap);

        var colors = new[]
        {
            new SKColor((byte)(30 + seed * 17 % 80), (byte)(90 + seed * 13 % 90), 220),
            new SKColor((byte)(235 - seed * 11 % 60), (byte)(150 + seed * 7 % 70), (byte)(60 + seed * 5 % 50)),
            new SKColor((byte)(110 + seed * 19 % 70), (byte)(70 + seed * 3 % 60), (byte)(205 - seed * 9 % 60))
        };

        using (var background = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(
                new SKPoint(0, 0),
                new SKPoint(width, height),
                colors,
                null,
                SKShaderTileMode.Clamp)
        })
        {
            canvas.DrawRect(0, 0, width, height, background);
        }

        using var paint = new SKPaint { IsAntialias = true };
        paint.Color = new SKColor(255, 255, 255, 190);
        canvas.DrawCircle(width * 0.72f, height * 0.28f, Math.Min(width, height) * 0.10f, paint);
        paint.Color = new SKColor(20, 24, 60, 150);
        canvas.DrawRoundRect(new SKRect(width * 0.10f, height * 0.55f, width * 0.48f, height * 0.82f), 14, 14, paint);
        paint.Color = new SKColor(255, 255, 255, 230);
        canvas.DrawRoundRect(new SKRect(width * 0.34f, height * 0.40f, width * 0.62f, height * 0.55f), 10, 10, paint);
        paint.Color = new SKColor((byte)(60 + seed * 23 % 150), (byte)(200 - seed * 9 % 80), 120, 220);
        canvas.DrawCircle(width * 0.50f, height * 0.68f, Math.Min(width, height) * 0.09f, paint);
        canvas.Flush();
        return bitmap;
    }

    public static string CreateTransparentPng(string directory, string fileName, int width = 200, int height = 160)
    {
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, fileName);
        var info = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var bitmap = new SKBitmap(info);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        using var red = new SKPaint { Color = new SKColor(230, 30, 30, 255), IsAntialias = false };
        canvas.DrawRect(width * 0.25f, height * 0.25f, width * 0.5f, height * 0.5f, red);
        using var blue = new SKPaint { Color = new SKColor(30, 60, 230, 180), IsAntialias = false };
        canvas.DrawRect(width * 0.55f, height * 0.55f, width * 0.3f, height * 0.3f, blue);
        canvas.Flush();

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        using var fs = File.Create(path);
        data.SaveTo(fs);
        return path;
    }

    public static string CreateCorruptJpg(string directory, string fileName)
    {
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, fileName);
        File.WriteAllBytes(path, [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01, 0x02, 0x03, 0x04, 0x05]);
        return path;
    }

    public static string CreateTextWithImageExtension(string directory, string fileName)
    {
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, fileName);
        File.WriteAllText(path, "This is not an image; it is plain text with an image extension.");
        return path;
    }

    public static void SaveBitmap(SKBitmap bitmap, string path, ImageFormat format, int quality = 90)
    {
        if (format == ImageFormat.Bmp)
        {
            WriteBmp24(bitmap, path);
            return;
        }

        using var image = SKImage.FromBitmap(bitmap);
        var skFormat = format switch
        {
            ImageFormat.Jpg => SKEncodedImageFormat.Jpeg,
            ImageFormat.Png => SKEncodedImageFormat.Png,
            ImageFormat.Webp => SKEncodedImageFormat.Webp,
            _ => throw new ArgumentOutOfRangeException(nameof(format))
        };
        using var data = image.Encode(skFormat, format == ImageFormat.Png ? 100 : quality);
        Assert.NotNull(data);
        using var fs = File.Create(path);
        data.SaveTo(fs);
    }

    public static void WriteBmp24(SKBitmap bitmap, string path)
    {
        using var converted = bitmap.ColorType == SKColorType.Bgra8888 ? bitmap.Copy() : bitmap.Copy(SKColorType.Bgra8888);
        Assert.NotNull(converted);
        int width = converted.Width;
        int height = converted.Height;
        int stride = (width * 3 + 3) & ~3;
        long imageSize = (long)stride * height;
        using var fs = File.Create(path);
        using var writer = new BinaryWriter(fs, Encoding.ASCII, leaveOpen: true);
        writer.Write((byte)'B');
        writer.Write((byte)'M');
        writer.Write((uint)(54 + imageSize));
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

        using var pixmap = converted.PeekPixels();
        byte[] src = new byte[width * 4];
        byte[] row = new byte[stride];
        for (int y = height - 1; y >= 0; y--)
        {
            Marshal.Copy(pixmap.GetPixels() + y * pixmap.RowBytes, src, 0, width * 4);
            Array.Clear(row, 0, row.Length);
            for (int x = 0; x < width; x++)
            {
                row[x * 3] = src[x * 4];
                row[x * 3 + 1] = src[x * 4 + 1];
                row[x * 3 + 2] = src[x * 4 + 2];
            }

            writer.Write(row, 0, stride);
        }
    }

    /// <summary>Creates a 60×40 JPEG with EXIF orientation 6 (rotate 90° CW) and distinct quadrant colours.</summary>
    public static string CreateExifOrientedJpeg(string directory, string fileName)
    {
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, fileName);

        var info = new SKImageInfo(60, 40, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var bitmap = new SKBitmap(info);
        using (var canvas = new SKCanvas(bitmap))
        {
            using var paint = new SKPaint { IsAntialias = false };
            paint.Color = new SKColor(255, 0, 0);
            canvas.DrawRect(0, 0, 30, 20, paint);
            paint.Color = new SKColor(0, 255, 0);
            canvas.DrawRect(30, 0, 30, 20, paint);
            paint.Color = new SKColor(0, 0, 255);
            canvas.DrawRect(0, 20, 30, 20, paint);
            paint.Color = new SKColor(255, 255, 0);
            canvas.DrawRect(30, 20, 30, 20, paint);
            canvas.Flush();
        }

        byte[] jpeg;
        using (var image = SKImage.FromBitmap(bitmap))
        using (var data = image.Encode(SKEncodedImageFormat.Jpeg, 100))
        {
            jpeg = data.ToArray();
        }

        // APP1 Exif segment with TIFF IFD0 Orientation = 6.
        var exifPayload = new List<byte>();
        exifPayload.AddRange(Encoding.ASCII.GetBytes("Exif\0\0"));
        byte[] tiff =
        [
            (byte)'I', (byte)'I', 0x2A, 0x00,
            0x08, 0x00, 0x00, 0x00,
            0x01, 0x00,
            0x12, 0x01,
            0x03, 0x00,
            0x01, 0x00, 0x00, 0x00,
            0x06, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00
        ];
        exifPayload.AddRange(tiff);
        int segmentLength = exifPayload.Count + 2;

        using var fs = File.Create(path);
        fs.WriteByte(0xFF);
        fs.WriteByte(0xD8);
        fs.WriteByte(0xFF);
        fs.WriteByte(0xE1);
        fs.WriteByte((byte)(segmentLength >> 8));
        fs.WriteByte((byte)(segmentLength & 0xFF));
        fs.Write(exifPayload.ToArray(), 0, exifPayload.Count);
        fs.Write(jpeg, 2, jpeg.Length - 2);
        return path;
    }

    public static SKBitmap Decode(string path) => SKBitmap.Decode(path) ?? throw new InvalidOperationException("Could not decode " + path);

    public static bool ColorsClose(SKColor a, SKColor b, int tolerance = 35) =>
        Math.Abs(a.Red - b.Red) <= tolerance && Math.Abs(a.Green - b.Green) <= tolerance && Math.Abs(a.Blue - b.Blue) <= tolerance;
}
