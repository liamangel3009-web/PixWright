using System.Diagnostics;
using PixWright.Core.Models;

namespace PixWright.Core.Imaging;

public interface IBatchImageProcessor
{
    BatchSummary Process(
        IReadOnlyList<BatchItem> items,
        ImageProcessingOptions options,
        string outputDirectory,
        CancellationToken cancellationToken,
        IProgress<BatchProgress>? progress = null);
}

public sealed class BatchImageProcessor : IBatchImageProcessor
{
    private readonly IImageProcessor _processor;

    public BatchImageProcessor(IImageProcessor? processor = null)
    {
        _processor = processor ?? new SkiaImageProcessor();
    }

    public BatchSummary Process(
        IReadOnlyList<BatchItem> items,
        ImageProcessingOptions options,
        string outputDirectory,
        CancellationToken cancellationToken,
        IProgress<BatchProgress>? progress = null)
    {
        var summary = new BatchSummary { TotalItems = items.Count };
        var stopwatch = Stopwatch.StartNew();

        if (items.Count == 0)
        {
            stopwatch.Stop();
            summary.Elapsed = stopwatch.Elapsed;
            return summary;
        }

        string outputDir = Path.GetFullPath(outputDirectory);
        try
        {
            Directory.CreateDirectory(outputDir);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or NotSupportedException)
        {
            throw new ImageProcessingException("The output folder could not be created. Choose a different output folder.", ex);
        }

        var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int total = items.Count;

        for (int i = 0; i < total; i++)
        {
            var item = items[i];

            if (cancellationToken.IsCancellationRequested)
            {
                summary.WasCancelled = true;
                break;
            }

            if (item.IsKnownInvalid)
            {
                string message = string.IsNullOrWhiteSpace(item.InvalidReason)
                    ? "Not a valid image file or the file is corrupt."
                    : item.InvalidReason!;
                summary.Errors.Add(new BatchItemError(item.InputPath, Path.GetFileName(item.InputPath), message));
                progress?.Report(new BatchProgress(i, total, item.InputPath, 1.0, (double)(i + 1) / total, null, message));
                continue;
            }

            var inlineProgress = new InlineProgress<double>(fraction =>
            {
                double overall = (i + Math.Clamp(fraction, 0, 1)) / total;
                progress?.Report(new BatchProgress(i, total, item.InputPath, fraction, overall, null, null));
            });

            try
            {
                progress?.Report(new BatchProgress(i, total, item.InputPath, 0, (double)i / total, null, null));
                var result = _processor.Process(item.InputPath, outputDir, options, reserved, cancellationToken, inlineProgress);
                summary.Results.Add(result);
                progress?.Report(new BatchProgress(i, total, item.InputPath, 1.0, (double)(i + 1) / total, result, null));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                summary.WasCancelled = true;
                break;
            }
            catch (ImageProcessingException ex)
            {
                summary.Errors.Add(new BatchItemError(item.InputPath, Path.GetFileName(item.InputPath), ex.Message));
                progress?.Report(new BatchProgress(i, total, item.InputPath, 1.0, (double)(i + 1) / total, null, ex.Message));
            }
            catch (UnauthorizedAccessException)
            {
                const string message = "PixWright does not have permission to read or write this file.";
                summary.Errors.Add(new BatchItemError(item.InputPath, Path.GetFileName(item.InputPath), message));
                progress?.Report(new BatchProgress(i, total, item.InputPath, 1.0, (double)(i + 1) / total, null, message));
            }
            catch (IOException ex)
            {
                string message = "File error: " + ex.Message;
                summary.Errors.Add(new BatchItemError(item.InputPath, Path.GetFileName(item.InputPath), message));
                progress?.Report(new BatchProgress(i, total, item.InputPath, 1.0, (double)(i + 1) / total, null, message));
            }
            catch (Exception)
            {
                const string message = "Unexpected error while processing this image. The file was skipped.";
                summary.Errors.Add(new BatchItemError(item.InputPath, Path.GetFileName(item.InputPath), message));
                progress?.Report(new BatchProgress(i, total, item.InputPath, 1.0, (double)(i + 1) / total, null, message));
            }
        }

        stopwatch.Stop();
        summary.Elapsed = stopwatch.Elapsed;
        return summary;
    }

    private sealed class InlineProgress<T> : IProgress<T>
    {
        private readonly Action<T> _handler;

        public InlineProgress(Action<T> handler) => _handler = handler;

        public void Report(T value) => _handler(value);
    }
}
