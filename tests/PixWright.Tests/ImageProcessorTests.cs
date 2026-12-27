using System.Text;
using PixWright.Core.Imaging;
using PixWright.Core.Models;
using SkiaSharp;
using Xunit;

namespace PixWright.Tests;

public sealed class ImageProcessorTests : IDisposable
{
    private readonly string _root;
    private readonly string _inputDir;
    private readonly string _outputDir;

    public ImageProcessorTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "PixWrightTests", Guid.NewGuid().ToString("N"));
        _inputDir = Path.Combine(_root, "input");
        _outputDir = Path.Combine(_root, "output");
        Directory.CreateDirectory(_inputDir);
        Directory.CreateDirectory(_outputDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch
        {
            // Best-effort test cleanup.
        }
    }

    private static ImageProcessingResult Convert(string input, string outputDir, ImageProcessingOptions options, string? outputOverride = null)
    {
        var processor = new SkiaImageProcessor();
        var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return processor.Process(input, outputOverride ?? outputDir, options, reserved, CancellationToken.None);
    }

    [Fact]
    public void JpgToWebp_ProducesRealWebpWithCorrectSize()
    {
        string input = TestImageFactory.CreateSample(_inputDir, "photo.jpg", ImageFormat.Jpg, 640, 480);
        byte[] originalHash = TestImageFactory.Sha256(input);

        var result = Convert(input, _outputDir, new ImageProcessingOptions { OutputFormat = ImageFormat.Webp, Quality = 80 });

        Assert.True(File.Exists(result.OutputPath));
        Assert.EndsWith(".webp", result.OutputPath, StringComparison.OrdinalIgnoreCase);
        byte[] bytes = File.ReadAllBytes(result.OutputPath);
        Assert.Equal("RIFF", Encoding.ASCII.GetString(bytes, 0, 4));
        Assert.Equal("WEBP", Encoding.ASCII.GetString(bytes, 8, 4));
        Assert.Equal(640, result.OriginalWidth);
        Assert.Equal(480, result.OriginalHeight);
        Assert.Equal(640, result.OutputWidth);
        Assert.Equal(480, result.OutputHeight);
        Assert.Equal(new FileInfo(input).Length, result.OriginalSizeBytes);
        Assert.Equal(new FileInfo(result.OutputPath).Length, result.OutputSizeBytes);
        Assert.Equal(ImageFormat.Webp, result.OutputFormat);
        Assert.Equal(ImageFormat.Jpg, result.InputFormat);
        Assert.Equal(originalHash, TestImageFactory.Sha256(input));

        using var decoded = TestImageFactory.Decode(result.OutputPath);
        Assert.Equal(640, decoded.Width);
        Assert.Equal(480, decoded.Height);
    }

    [Fact]
    public void PngToJpg_UsesChosenBackgroundForTransparency()
    {
        string input = TestImageFactory.CreateTransparentPng(_inputDir, "transparent.png", 200, 160);
        byte[] originalHash = TestImageFactory.Sha256(input);

        var result = Convert(input, _outputDir, new ImageProcessingOptions
        {
            OutputFormat = ImageFormat.Jpg,
            Quality = 95,
            BackgroundHex = "#00FF00"
        });

        Assert.EndsWith(".jpg", result.OutputPath, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(originalHash, TestImageFactory.Sha256(input));

        using var decoded = TestImageFactory.Decode(result.OutputPath);
        SKColor corner = decoded.GetPixel(5, 5);
        SKColor center = decoded.GetPixel(decoded.Width / 2, decoded.Height / 2);
        Assert.True(corner.Green > 220 && corner.Red < 45 && corner.Blue < 45, $"Expected green background, got {corner}");
        Assert.True(center.Red > 190 && center.Green < 70 && center.Blue < 70, $"Expected red center, got {center}");
        Assert.Equal(255, corner.Alpha);
    }

    [Fact]
    public void PngToJpg_DefaultsToWhiteBackground()
    {
        string input = TestImageFactory.CreateTransparentPng(_inputDir, "transparent_default.png", 120, 120);
        var result = Convert(input, _outputDir, new ImageProcessingOptions { OutputFormat = ImageFormat.Jpg, Quality = 95 });
        using var decoded = TestImageFactory.Decode(result.OutputPath);
        SKColor corner = decoded.GetPixel(3, 3);
        Assert.True(corner.Red > 235 && corner.Green > 235 && corner.Blue > 235, $"Expected white background, got {corner}");
    }

    [Fact]
    public void JpegCompression_LowerQualityIsSmallerAndStatsComeFromRealFiles()
    {
        string input = TestImageFactory.CreateSample(_inputDir, "compress.jpg", ImageFormat.Jpg, 900, 650, quality: 98);
        byte[] originalHash = TestImageFactory.Sha256(input);

        var high = Convert(input, _outputDir, new ImageProcessingOptions { OutputFormat = ImageFormat.Jpg, Quality = 90 });
        var low = Convert(input, _outputDir, new ImageProcessingOptions { OutputFormat = ImageFormat.Jpg, Quality = 30 });

        Assert.True(low.OutputSizeBytes < high.OutputSizeBytes,
            $"Expected quality 30 ({low.OutputSizeBytes}) to be smaller than quality 90 ({high.OutputSizeBytes}).");
        Assert.Equal(high.OriginalSizeBytes - high.OutputSizeBytes, high.BytesSaved);
        Assert.Equal((1.0 - (double)high.OutputSizeBytes / high.OriginalSizeBytes) * 100, high.CompressionPercent, 6);
        Assert.Equal(originalHash, TestImageFactory.Sha256(input));

        using var lowDecoded = TestImageFactory.Decode(low.OutputPath);
        Assert.Equal(900, lowDecoded.Width);
        Assert.Equal(650, lowDecoded.Height);
    }

    [Fact]
    public void PngCompression_IsLosslessAndPreservesAlpha()
    {
        string input = TestImageFactory.CreateTransparentPng(_inputDir, "alpha.png", 240, 180);
        var result = Convert(input, _outputDir, new ImageProcessingOptions { OutputFormat = ImageFormat.Png, Quality = 50 });

        using var original = TestImageFactory.Decode(input);
        using var output = TestImageFactory.Decode(result.OutputPath);
        Assert.Equal(original.Width, output.Width);
        Assert.Equal(original.Height, output.Height);
        Assert.Equal(0, original.GetPixel(5, 5).Alpha);
        Assert.Equal(0, output.GetPixel(5, 5).Alpha);
        Assert.Equal(255, output.GetPixel(output.Width / 2, output.Height / 2).Alpha);
        Assert.True(TestImageFactory.ColorsClose(original.GetPixel(output.Width / 2, output.Height / 2), output.GetPixel(output.Width / 2, output.Height / 2), 2));
        Assert.True(result.OutputSizeBytes > 0);
        Assert.Equal(result.OutputSizeBytes, new FileInfo(result.OutputPath).Length);
    }

    [Fact]
    public void WebpConversion_WebpToPngWorks()
    {
        string input = TestImageFactory.CreateSample(_inputDir, "source.webp", ImageFormat.Webp, 500, 350);
        var result = Convert(input, _outputDir, new ImageProcessingOptions { OutputFormat = ImageFormat.Png });

        Assert.EndsWith(".png", result.OutputPath, StringComparison.OrdinalIgnoreCase);
        byte[] sig = File.ReadAllBytes(result.OutputPath).Take(8).ToArray();
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, sig);
        Assert.Equal(ImageFormat.Webp, result.InputFormat);
        Assert.Equal(ImageFormat.Png, result.OutputFormat);
        using var decoded = TestImageFactory.Decode(result.OutputPath);
        Assert.Equal(500, decoded.Width);
        Assert.Equal(350, decoded.Height);
    }

    [Fact]
    public void BmpConversion_SupportsBothDirectionsAndRealBmpHeader()
    {
        string png = TestImageFactory.CreateSample(_inputDir, "for_bmp.png", ImageFormat.Png, 220, 140);
        var toBmp = Convert(png, _outputDir, new ImageProcessingOptions { OutputFormat = ImageFormat.Bmp });

        byte[] bytes = File.ReadAllBytes(toBmp.OutputPath);
        Assert.Equal((byte)'B', bytes[0]);
        Assert.Equal((byte)'M', bytes[1]);
        int stride = (220 * 3 + 3) & ~3;
        Assert.Equal(54L + (long)stride * 140, new FileInfo(toBmp.OutputPath).Length);
        using (var decoded = TestImageFactory.Decode(toBmp.OutputPath))
        {
            Assert.Equal(220, decoded.Width);
            Assert.Equal(140, decoded.Height);
        }

        var bmpToJpg = Convert(toBmp.OutputPath, _outputDir, new ImageProcessingOptions { OutputFormat = ImageFormat.Jpg, Quality = 85 });
        Assert.EndsWith(".jpg", bmpToJpg.OutputPath, StringComparison.OrdinalIgnoreCase);
        byte[] jpg = File.ReadAllBytes(bmpToJpg.OutputPath);
        Assert.Equal(0xFF, jpg[0]);
        Assert.Equal(0xD8, jpg[1]);
        using var decodedJpg = TestImageFactory.Decode(bmpToJpg.OutputPath);
        Assert.Equal(220, decodedJpg.Width);
        Assert.Equal(140, decodedJpg.Height);
    }

    [Fact]
    public void BmpConversion_FlattensTransparencyOntoChosenBackground()
    {
        string input = TestImageFactory.CreateTransparentPng(_inputDir, "transparent_bmp.png", 100, 100);
        var result = Convert(input, _outputDir, new ImageProcessingOptions { OutputFormat = ImageFormat.Bmp, BackgroundHex = "#FF0000" });
        using var decoded = TestImageFactory.Decode(result.OutputPath);
        SKColor corner = decoded.GetPixel(4, 4);
        Assert.True(corner.Red > 235 && corner.Green < 20 && corner.Blue < 20, $"Expected red background, got {corner}");
    }

    [Fact]
    public void CustomResizing_DimensionsUnlockedResizesExactly()
    {
        string input = TestImageFactory.CreateSample(_inputDir, "resize.png", ImageFormat.Png, 800, 600);
        var result = Convert(input, _outputDir, new ImageProcessingOptions
        {
            OutputFormat = ImageFormat.Png,
            ResizeMode = ResizeMode.Dimensions,
            TargetWidth = 400,
            TargetHeight = 200,
            PreserveAspectRatio = false
        });

        Assert.Equal(400, result.OutputWidth);
        Assert.Equal(200, result.OutputHeight);
        Assert.True(result.WasResized);
        Assert.False(result.WasUpscaled);
        using var decoded = TestImageFactory.Decode(result.OutputPath);
        Assert.Equal(400, decoded.Width);
        Assert.Equal(200, decoded.Height);
    }

    [Fact]
    public void AspectRatioPreservation_AndNoUpscaleByDefault()
    {
        var lockedWidth = new ImageProcessingOptions { OutputFormat = ImageFormat.Png, ResizeMode = ResizeMode.Dimensions, TargetWidth = 400, PreserveAspectRatio = true };
        Assert.Equal((400, 300), ResizeCalculator.Compute(800, 600, lockedWidth));

        var lockedBoth = new ImageProcessingOptions { OutputFormat = ImageFormat.Png, ResizeMode = ResizeMode.Dimensions, TargetWidth = 400, TargetHeight = 400, PreserveAspectRatio = true };
        Assert.Equal((400, 300), ResizeCalculator.Compute(800, 600, lockedBoth));

        var wouldUpscale = new ImageProcessingOptions { OutputFormat = ImageFormat.Png, ResizeMode = ResizeMode.Dimensions, TargetWidth = 2000, PreserveAspectRatio = true };
        Assert.Equal((800, 600), ResizeCalculator.Compute(800, 600, wouldUpscale));

        var allowedUpscale = wouldUpscale with { AllowUpscaling = true };
        Assert.Equal((2000, 1500), ResizeCalculator.Compute(800, 600, allowedUpscale));

        var percentDown = new ImageProcessingOptions { OutputFormat = ImageFormat.Png, ResizeMode = ResizeMode.Percentage, ScalePercent = 50 };
        Assert.Equal((400, 300), ResizeCalculator.Compute(800, 600, percentDown));

        var percentUpBlocked = new ImageProcessingOptions { OutputFormat = ImageFormat.Png, ResizeMode = ResizeMode.Percentage, ScalePercent = 150 };
        Assert.Equal((800, 600), ResizeCalculator.Compute(800, 600, percentUpBlocked));

        var percentUpAllowed = percentUpBlocked with { AllowUpscaling = true };
        Assert.Equal((1200, 900), ResizeCalculator.Compute(800, 600, percentUpAllowed));

        var fullHd = new ImageProcessingOptions { OutputFormat = ImageFormat.Jpg, ResizeMode = ResizeMode.Preset, Preset = ResizePreset.FullHd };
        Assert.Equal((1440, 1080), ResizeCalculator.Compute(4000, 3000, fullHd));

        var smallPreset = fullHd with { Preset = ResizePreset.Hd };
        Assert.Equal((800, 600), ResizeCalculator.Compute(800, 600, smallPreset));

        var email = new ImageProcessingOptions { OutputFormat = ImageFormat.Jpg, ResizeMode = ResizeMode.Preset, Preset = ResizePreset.Email };
        Assert.Equal((1000, 1280), ResizeCalculator.Compute(4000, 5120, email));
    }

    [Fact]
    public void PercentResizing_ActuallyChangesOutputPixels()
    {
        string input = TestImageFactory.CreateSample(_inputDir, "percent.png", ImageFormat.Png, 800, 600);
        var result = Convert(input, _outputDir, new ImageProcessingOptions
        {
            OutputFormat = ImageFormat.Webp,
            Quality = 85,
            ResizeMode = ResizeMode.Percentage,
            ScalePercent = 25
        });

        Assert.Equal(200, result.OutputWidth);
        Assert.Equal(150, result.OutputHeight);
        Assert.True(result.WasResized);
        using var decoded = TestImageFactory.Decode(result.OutputPath);
        Assert.Equal(200, decoded.Width);
        Assert.Equal(150, decoded.Height);
    }

    [Fact]
    public void PresetResizing_UpscalesOnlyWhenExplicitlyAllowed()
    {
        string input = TestImageFactory.CreateSample(_inputDir, "preset.png", ImageFormat.Png, 320, 240);
        var blocked = Convert(input, _outputDir, new ImageProcessingOptions
        {
            OutputFormat = ImageFormat.Png,
            ResizeMode = ResizeMode.Preset,
            Preset = ResizePreset.FullHd,
            AllowUpscaling = false
        });
        Assert.Equal(320, blocked.OutputWidth);
        Assert.Equal(240, blocked.OutputHeight);
        Assert.False(blocked.WasUpscaled);

        var allowed = Convert(input, _outputDir, new ImageProcessingOptions
        {
            OutputFormat = ImageFormat.Png,
            ResizeMode = ResizeMode.Preset,
            Preset = ResizePreset.FullHd,
            AllowUpscaling = true
        });
        Assert.Equal(1440, allowed.OutputWidth);
        Assert.Equal(1080, allowed.OutputHeight);
        Assert.True(allowed.WasUpscaled);
    }

    [Fact]
    public void TransparentPng_ToPngAndWebp_PreservesAlpha()
    {
        string input = TestImageFactory.CreateTransparentPng(_inputDir, "alpha_keep.png", 200, 160);
        foreach (var format in new[] { ImageFormat.Png, ImageFormat.Webp })
        {
            var result = Convert(input, _outputDir, new ImageProcessingOptions { OutputFormat = format, Quality = 95 });
            using var decoded = TestImageFactory.Decode(result.OutputPath);
            Assert.Equal(0, decoded.GetPixel(3, 3).Alpha);
            SKColor center = decoded.GetPixel(decoded.Width / 2, decoded.Height / 2);
            Assert.True(center.Alpha >= 250, $"{format}: center alpha was {center.Alpha}");
            Assert.True(center.Red > 190 && center.Green < 70, $"{format}: center colour was {center}");
        }
    }

    [Fact]
    public void ExifOrientation_IsAppliedAndPixelsAreRotatedCorrectly()
    {
        string input = TestImageFactory.CreateExifOrientedJpeg(_inputDir, "oriented.jpg");
        Assert.Equal((60, 40), ResizeCalculator.Compute(60, 40, new ImageProcessingOptions()));

        var result = Convert(input, _outputDir, new ImageProcessingOptions { OutputFormat = ImageFormat.Png });
        // Dimensions are reported in display orientation after EXIF orientation has been applied.
        Assert.Equal(40, result.OriginalWidth);
        Assert.Equal(60, result.OriginalHeight);
        Assert.Equal(40, result.OutputWidth);
        Assert.Equal(60, result.OutputHeight);

        using var decoded = TestImageFactory.Decode(result.OutputPath);
        Assert.Equal(40, decoded.Width);
        Assert.Equal(60, decoded.Height);

        // Rotate 90° clockwise: original bottom-left blue -> top-left; top-left red -> top-right;
        // bottom-right yellow -> bottom-left; top-right green -> bottom-right.
        Assert.True(TestImageFactory.ColorsClose(decoded.GetPixel(8, 8), new SKColor(0, 0, 255), 55), $"Top-left was {decoded.GetPixel(8, 8)}");
        Assert.True(TestImageFactory.ColorsClose(decoded.GetPixel(32, 8), new SKColor(255, 0, 0), 55), $"Top-right was {decoded.GetPixel(32, 8)}");
        Assert.True(TestImageFactory.ColorsClose(decoded.GetPixel(8, 52), new SKColor(255, 255, 0), 80), $"Bottom-left was {decoded.GetPixel(8, 52)}");
        Assert.True(TestImageFactory.ColorsClose(decoded.GetPixel(32, 52), new SKColor(0, 255, 0), 70), $"Bottom-right was {decoded.GetPixel(32, 52)}");
    }

    [Fact]
    public void BatchProcessing_FiftyImages_AllSucceedWithProgress()
    {
        var formats = new[] { ImageFormat.Jpg, ImageFormat.Png, ImageFormat.Webp, ImageFormat.Bmp };
        var extensions = new[] { ".jpg", ".png", ".webp", ".bmp" };
        var inputs = new List<BatchItem>();
        var hashes = new Dictionary<string, byte[]>();

        for (int i = 0; i < 50; i++)
        {
            string name = i == 7 ? $"slika čšžčćđ 07{extensions[i % 4]}" : $"batch_image_{i:00}{extensions[i % 4]}";
            string path = TestImageFactory.CreateSample(_inputDir, name, formats[i % 4], 320, 240, i % 4 == 0 ? 90 : 92);
            inputs.Add(new BatchItem(path));
            hashes[path] = TestImageFactory.Sha256(path);
        }

        var progressEvents = new List<BatchProgress>();
        var progress = new SyncProgress<BatchProgress>(p => progressEvents.Add(p));
        var batch = new BatchImageProcessor();

        BatchSummary summary = batch.Process(inputs, new ImageProcessingOptions
        {
            OutputFormat = ImageFormat.Webp,
            Quality = 75,
            ResizeMode = ResizeMode.Preset,
            Preset = ResizePreset.FullHd
        }, _outputDir, CancellationToken.None, progress);

        Assert.False(summary.WasCancelled);
        Assert.Equal(50, summary.TotalItems);
        Assert.Equal(50, summary.CompletedCount);
        Assert.Empty(summary.Errors);
        Assert.Equal(50, summary.Results.Count);
        Assert.All(summary.Results, r =>
        {
            Assert.True(File.Exists(r.OutputPath));
            Assert.EndsWith(".webp", r.OutputPath, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(r.OutputSizeBytes, new FileInfo(r.OutputPath).Length);
            Assert.Equal(ImageFormat.Webp, r.OutputFormat);
        });
        Assert.Equal(50, Directory.GetFiles(_outputDir, "*.webp").Length);
        Assert.All(hashes, pair => Assert.Equal(pair.Value, TestImageFactory.Sha256(pair.Key)));
        Assert.Contains(progressEvents, p => p.Result != null && p.OverallFraction >= 1.0);
        Assert.True(progressEvents.Count >= 100);
        Assert.True(summary.Elapsed > TimeSpan.Zero);
    }

    [Fact]
    public void BatchProcessing_SkipsInvalidFilesAndContinues()
    {
        string valid1 = TestImageFactory.CreateSample(_inputDir, "valid1.jpg", ImageFormat.Jpg, 320, 240);
        string valid2 = TestImageFactory.CreateSample(_inputDir, "valid2.png", ImageFormat.Png, 320, 240);
        string corrupt = TestImageFactory.CreateCorruptJpg(_inputDir, "broken.jpg");
        string fakePng = TestImageFactory.CreateTextWithImageExtension(_inputDir, "not_an_image.png");
        string empty = Path.Combine(_inputDir, "empty.webp");
        File.WriteAllBytes(empty, []);

        var items = new List<BatchItem>
        {
            new(valid1),
            new(corrupt), // will fail inside the processor
            new(valid2),
            new(fakePng, IsKnownInvalid: true, InvalidReason: "Not a valid image file or the file is corrupt."),
            new(empty)
        };

        var batch = new BatchImageProcessor();
        BatchSummary summary = batch.Process(items, new ImageProcessingOptions { OutputFormat = ImageFormat.Jpg, Quality = 80 }, _outputDir, CancellationToken.None);

        Assert.Equal(5, summary.TotalItems);
        Assert.Equal(2, summary.CompletedCount);
        Assert.Equal(3, summary.FailedCount);
        Assert.Equal(2, Directory.GetFiles(_outputDir, "*.jpg").Length);
        Assert.All(summary.Errors, e => Assert.False(string.IsNullOrWhiteSpace(e.Message)));
        Assert.Contains(summary.Errors, e => e.FileName == "broken.jpg");
        Assert.Contains(summary.Errors, e => e.FileName == "not_an_image.png");
        Assert.Contains(summary.Errors, e => e.FileName == "empty.webp");
        Assert.True(File.Exists(corrupt));

        var direct = Assert.Throws<ImageProcessingException>(() =>
            Convert(corrupt, _outputDir, new ImageProcessingOptions { OutputFormat = ImageFormat.Png }));
        Assert.Contains("valid image", direct.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void VeryLargeImage_ProcessesAndResizesCorrectly()
    {
        string input = TestImageFactory.CreateSample(_inputDir, "large_6000x4000.jpg", ImageFormat.Jpg, 6000, 4000, quality: 85);
        Assert.True(new FileInfo(input).Length > 50_000);

        var result = Convert(input, _outputDir, new ImageProcessingOptions
        {
            OutputFormat = ImageFormat.Webp,
            Quality = 75,
            ResizeMode = ResizeMode.Preset,
            Preset = ResizePreset.FullHd
        });

        Assert.Equal(6000, result.OriginalWidth);
        Assert.Equal(4000, result.OriginalHeight);
        Assert.Equal(1620, result.OutputWidth);
        Assert.Equal(1080, result.OutputHeight);
        Assert.True(result.OutputSizeBytes > 0);
        using var decoded = TestImageFactory.Decode(result.OutputPath);
        Assert.Equal(1620, decoded.Width);
        Assert.Equal(1080, decoded.Height);
    }

    [Fact]
    public void UnicodeFilenames_AreHandledWithoutLosingCharacters()
    {
        string name = "Čšžčćđ lešnik 你好 фото (kopija).png";
        string input = TestImageFactory.CreateSample(_inputDir, name, ImageFormat.Png, 300, 200);
        var result = Convert(input, _outputDir, new ImageProcessingOptions { OutputFormat = ImageFormat.Jpg, Quality = 82 });

        Assert.True(File.Exists(result.OutputPath));
        Assert.StartsWith("Čšžčćđ lešnik 你好 фото (kopija)", result.OutputFileName);
        Assert.EndsWith(".jpg", result.OutputFileName, StringComparison.OrdinalIgnoreCase);
        using var decoded = TestImageFactory.Decode(result.OutputPath);
        Assert.Equal(300, decoded.Width);
    }

    [Fact]
    public void OutputFilenames_AreSafeUniqueAndNeverOverwrite()
    {
        Assert.Equal("my_file_", OutputPathResolver.SanitizeBaseName("  my:file?  "));
        Assert.Equal("_CON", OutputPathResolver.SanitizeBaseName("CON"));
        Assert.Equal("image", OutputPathResolver.SanitizeBaseName("..."));
        Assert.Equal(100, OutputPathResolver.SanitizeBaseName(new string('a', 180)).Length);
        Assert.Equal("čšž lešnik", OutputPathResolver.SanitizeBaseName("čšž lešnik"));

        string input = TestImageFactory.CreateSample(_inputDir, "same.png", ImageFormat.Png, 160, 120);
        byte[] originalHash = TestImageFactory.Sha256(input);

        var first = Convert(input, _inputDir, new ImageProcessingOptions { OutputFormat = ImageFormat.Png });
        Assert.NotEqual(Path.GetFullPath(input), first.OutputPath, StringComparer.OrdinalIgnoreCase);
        Assert.EndsWith("same_pixwright.png", first.OutputPath, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(originalHash, TestImageFactory.Sha256(input));

        byte[] firstOutputHash = TestImageFactory.Sha256(first.OutputPath);
        var second = Convert(input, _inputDir, new ImageProcessingOptions { OutputFormat = ImageFormat.Png });
        Assert.NotEqual(first.OutputPath, second.OutputPath, StringComparer.OrdinalIgnoreCase);
        Assert.EndsWith("same_pixwright (2).png", second.OutputPath, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(firstOutputHash, TestImageFactory.Sha256(first.OutputPath));

        // A pre-existing file in the output folder must never be overwritten.
        string existing = Path.Combine(_outputDir, "existing.jpg");
        File.WriteAllText(existing, "USER FILE - DO NOT OVERWRITE");
        string png = TestImageFactory.CreateSample(_inputDir, "existing.png", ImageFormat.Png, 160, 120);
        var converted = Convert(png, _outputDir, new ImageProcessingOptions { OutputFormat = ImageFormat.Jpg });
        Assert.NotEqual(Path.GetFullPath(existing), converted.OutputPath, StringComparer.OrdinalIgnoreCase);
        Assert.Equal("USER FILE - DO NOT OVERWRITE", File.ReadAllText(existing));
    }

    [Fact]
    public void BatchWithDuplicateBaseNames_GeneratesDistinctOutputs()
    {
        string dirA = Path.Combine(_inputDir, "A");
        string dirB = Path.Combine(_inputDir, "B");
        string a = TestImageFactory.CreateSample(dirA, "photo.png", ImageFormat.Png, 200, 150);
        string b = TestImageFactory.CreateSample(dirB, "photo.png", ImageFormat.Png, 220, 150);
        string existing = Path.Combine(_outputDir, "photo.jpg");
        File.WriteAllText(existing, "existing file");

        var batch = new BatchImageProcessor();
        BatchSummary summary = batch.Process(
            [new BatchItem(a), new BatchItem(b)],
            new ImageProcessingOptions { OutputFormat = ImageFormat.Jpg, Quality = 85 },
            _outputDir,
            CancellationToken.None);

        Assert.Equal(2, summary.CompletedCount);
        Assert.Empty(summary.Errors);
        Assert.NotEqual(summary.Results[0].OutputPath, summary.Results[1].OutputPath, StringComparer.OrdinalIgnoreCase);
        Assert.True(File.Exists(summary.Results[0].OutputPath));
        Assert.True(File.Exists(summary.Results[1].OutputPath));
        Assert.Equal("existing file", File.ReadAllText(existing));
    }

    [Fact]
    public void NoOriginalFileOverwritten_AcrossAllOutputFormats()
    {
        string input = TestImageFactory.CreateSample(_inputDir, "protected.jpg", ImageFormat.Jpg, 400, 300, quality: 90);
        byte[] before = TestImageFactory.Sha256(input);

        foreach (var format in ImageFormatExtensions.All)
        {
            var result = Convert(input, _inputDir, new ImageProcessingOptions { OutputFormat = format, Quality = 80 });
            Assert.NotEqual(Path.GetFullPath(input), result.OutputPath, StringComparer.OrdinalIgnoreCase);
            Assert.True(File.Exists(result.OutputPath));
            Assert.Equal(before, TestImageFactory.Sha256(input));
        }

        Assert.Equal(before, TestImageFactory.Sha256(input));
    }

    [Fact]
    public void BatchCancellation_StopsPromptlyLeavesNoTempFilesAndKeepsCompletedOutputs()
    {
        var inputs = new List<BatchItem>();
        for (int i = 0; i < 8; i++)
        {
            inputs.Add(new BatchItem(TestImageFactory.CreateSample(_inputDir, $"cancel_{i}.jpg", ImageFormat.Jpg, 1200, 900)));
        }

        using var cts = new CancellationTokenSource();
        var progress = new SyncProgress<BatchProgress>(p =>
        {
            if (p.Result != null)
            {
                cts.Cancel();
            }
        });

        var batch = new BatchImageProcessor();
        BatchSummary summary = batch.Process(inputs, new ImageProcessingOptions { OutputFormat = ImageFormat.Webp, Quality = 80 }, _outputDir, cts.Token, progress);

        Assert.True(summary.WasCancelled);
        Assert.Equal(1, summary.CompletedCount);
        Assert.True(summary.CompletedCount < inputs.Count);
        Assert.Empty(Directory.GetFiles(_outputDir, ".pixwright-*"));
        Assert.All(summary.Results, r => Assert.True(File.Exists(r.OutputPath)));
    }

    [Fact]
    public void ImageProbe_ReportsActualFormatAndFriendlyErrors()
    {
        string pngWithJpgExtension = TestImageFactory.CreateSample(_inputDir, "actually_png.jpg", ImageFormat.Png, 150, 100);
        var probe = ImageProbe.Probe(pngWithJpgExtension);
        Assert.True(probe.IsValid);
        Assert.Equal(ImageFormat.Png, probe.ActualFormat);
        Assert.Equal(ImageFormat.Jpg, probe.ExtensionFormat);
        Assert.Equal(150, probe.Width);
        Assert.Equal(100, probe.Height);

        string corrupt = TestImageFactory.CreateCorruptJpg(_inputDir, "probe_bad.jpg");
        var bad = ImageProbe.Probe(corrupt);
        Assert.False(bad.IsValid);
        Assert.False(string.IsNullOrWhiteSpace(bad.ErrorMessage));

        string oriented = TestImageFactory.CreateExifOrientedJpeg(_inputDir, "probe_oriented.jpg");
        var orientedProbe = ImageProbe.Probe(oriented);
        Assert.True(orientedProbe.IsValid);
        Assert.Equal(40, orientedProbe.Width);
        Assert.Equal(60, orientedProbe.Height);
    }

    private sealed class SyncProgress<T> : IProgress<T>
    {
        private readonly Action<T> _action;
        public SyncProgress(Action<T> action) => _action = action;
        public void Report(T value) => _action(value);
    }
}
