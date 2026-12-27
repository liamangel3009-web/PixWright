using PixWright.Core.Models;

namespace PixWright.Core.Imaging;

public sealed class ImageProcessingException : Exception
{
    public ImageProcessingException(string message) : base(message)
    {
    }

    public ImageProcessingException(string message, Exception innerException) : base(message, innerException)
    {
    }
}

public sealed record ImageProbeResult(
    bool IsValid,
    int Width,
    int Height,
    ImageFormat? ActualFormat,
    ImageFormat? ExtensionFormat,
    long FileSizeBytes,
    string? ErrorMessage);

public sealed record ImageProcessingResult(
    string InputPath,
    string OutputPath,
    string OutputFileName,
    ImageFormat InputFormat,
    ImageFormat OutputFormat,
    long OriginalSizeBytes,
    long OutputSizeBytes,
    int OriginalWidth,
    int OriginalHeight,
    int OutputWidth,
    int OutputHeight,
    int Quality,
    bool WasResized,
    bool WasUpscaled,
    TimeSpan Duration)
{
    public long BytesSaved => OriginalSizeBytes - OutputSizeBytes;

    public double CompressionPercent =>
        OriginalSizeBytes <= 0 ? 0 : (1.0 - (double)OutputSizeBytes / OriginalSizeBytes) * 100.0;
}

public sealed record BatchItem(string InputPath, bool IsKnownInvalid = false, string? InvalidReason = null);

public sealed record BatchItemError(string InputPath, string FileName, string Message);

public sealed record BatchProgress(
    int ItemIndex,
    int TotalItems,
    string InputPath,
    double ItemFraction,
    double OverallFraction,
    ImageProcessingResult? Result,
    string? ErrorMessage);

public sealed class BatchSummary
{
    public List<ImageProcessingResult> Results { get; } = [];
    public List<BatchItemError> Errors { get; } = [];
    public int TotalItems { get; set; }
    public int CompletedCount => Results.Count;
    public int FailedCount => Errors.Count;
    public bool WasCancelled { get; set; }
    public TimeSpan Elapsed { get; set; }
    public long TotalOriginalBytes => Results.Sum(r => r.OriginalSizeBytes);
    public long TotalOutputBytes => Results.Sum(r => r.OutputSizeBytes);
    public long TotalSavedBytes => TotalOriginalBytes - TotalOutputBytes;
    public double OverallCompressionPercent =>
        TotalOriginalBytes <= 0 ? 0 : (1.0 - (double)TotalOutputBytes / TotalOriginalBytes) * 100.0;
}
