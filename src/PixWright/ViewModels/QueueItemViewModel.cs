using System.IO;
using System.Windows.Media;
using PixWright.Core.Imaging;
using PixWright.Core.Models;
using PixWright.Core.Utilities;

namespace PixWright.ViewModels;

public enum QueueItemStatus
{
    Queued,
    Invalid,
    Processing,
    Completed,
    Failed,
    Cancelled
}

public sealed class QueueItemViewModel : ObservableObject
{
    private QueueItemStatus _status = QueueItemStatus.Queued;
    private ImageFormat _inputFormat;
    private int _width;
    private int _height;
    private long _originalSizeBytes;
    private ImageFormat _outputFormat;
    private double _progress;
    private long _estimatedOutputBytes;
    private string? _errorMessage;
    private ImageSource? _thumbnail;
    private ImageSource? _beforePreview;
    private ImageSource? _afterPreview;
    private ImageProcessingResult? _result;
    private bool _isProbed;

    public QueueItemViewModel(string inputPath, ImageFormat extensionFormat, long originalSizeBytes, ImageFormat outputFormat)
    {
        InputPath = Path.GetFullPath(inputPath);
        FileName = Path.GetFileName(InputPath);
        FolderPath = Path.GetDirectoryName(InputPath) ?? string.Empty;
        _inputFormat = extensionFormat;
        _originalSizeBytes = originalSizeBytes;
        _outputFormat = outputFormat;
    }

    public string InputPath { get; }
    public string FileName { get; }
    public string FolderPath { get; }

    public QueueItemStatus Status
    {
        get => _status;
        private set
        {
            if (SetProperty(ref _status, value))
            {
                NotifyStatusDependents();
            }
        }
    }

    public bool IsDecodable { get; private set; } = true;
    public bool IsProbed
    {
        get => _isProbed;
        private set => SetProperty(ref _isProbed, value);
    }

    public ImageFormat InputFormat
    {
        get => _inputFormat;
        private set
        {
            if (SetProperty(ref _inputFormat, value))
            {
                OnPropertyChanged(nameof(InputFormatText));
            }
        }
    }

    public int Width
    {
        get => _width;
        private set
        {
            if (SetProperty(ref _width, value))
            {
                OnPropertyChanged(nameof(DimensionsText));
            }
        }
    }

    public int Height
    {
        get => _height;
        private set
        {
            if (SetProperty(ref _height, value))
            {
                OnPropertyChanged(nameof(DimensionsText));
            }
        }
    }

    public long OriginalSizeBytes
    {
        get => _originalSizeBytes;
        private set
        {
            if (SetProperty(ref _originalSizeBytes, value))
            {
                OnPropertyChanged(nameof(OriginalSizeText));
                OnPropertyChanged(nameof(PreviewBeforeInfo));
            }
        }
    }

    public ImageFormat OutputFormat
    {
        get => _outputFormat;
        private set
        {
            if (SetProperty(ref _outputFormat, value))
            {
                OnPropertyChanged(nameof(OutputFormatText));
            }
        }
    }

    public double Progress
    {
        get => _progress;
        private set
        {
            if (SetProperty(ref _progress, Math.Clamp(value, 0, 100)))
            {
                OnPropertyChanged(nameof(StatusText));
            }
        }
    }

    public string? ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (SetProperty(ref _errorMessage, value))
            {
                OnPropertyChanged(nameof(ErrorTooltip));
            }
        }
    }

    public ImageSource? Thumbnail
    {
        get => _thumbnail;
        private set
        {
            if (SetProperty(ref _thumbnail, value))
            {
                OnPropertyChanged(nameof(BeforeImage));
            }
        }
    }

    public ImageProcessingResult? Result
    {
        get => _result;
        private set
        {
            if (SetProperty(ref _result, value))
            {
                NotifyResultDependents();
            }
        }
    }

    public string InputFormatText => InputFormat.DisplayName();
    public string OutputFormatText => OutputFormat.DisplayName();
    public string OriginalSizeText => Formatting.FormatBytes(OriginalSizeBytes);
    public string DimensionsText => Width > 0 && Height > 0 ? Formatting.FormatDimensions(Width, Height) : "—";

    public string StatusText => Status switch
    {
        QueueItemStatus.Queued => "Ready",
        QueueItemStatus.Invalid => "Invalid image",
        QueueItemStatus.Processing => $"Converting {Progress:0}%",
        QueueItemStatus.Completed => "Completed",
        QueueItemStatus.Failed => "Failed",
        QueueItemStatus.Cancelled => "Cancelled",
        _ => "Ready"
    };

    public string SizeColumnText
    {
        get
        {
            if (Status == QueueItemStatus.Completed && Result != null)
            {
                return Formatting.FormatBytes(Result.OutputSizeBytes);
            }

            if (Status == QueueItemStatus.Invalid)
            {
                return "—";
            }

            return _estimatedOutputBytes > 0 ? "≈ " + Formatting.FormatBytes(_estimatedOutputBytes) : "—";
        }
    }

    public string ErrorTooltip => string.IsNullOrWhiteSpace(ErrorMessage) ? string.Empty : ErrorMessage!;

    public ImageSource? BeforeImage => _beforePreview ?? _thumbnail;
    public ImageSource? AfterImage => _afterPreview;
    public bool HasAfterImage => _afterPreview != null;

    public string PreviewBeforeInfo => Width > 0
        ? $"{InputFormatText} · {Formatting.FormatDimensions(Width, Height)} · {Formatting.FormatBytes(OriginalSizeBytes)}"
        : OriginalSizeText;

    public string PreviewAfterInfo => Result != null
        ? $"{Result.OutputFormat.DisplayName()} · {Formatting.FormatDimensions(Result.OutputWidth, Result.OutputHeight)} · {Formatting.FormatBytes(Result.OutputSizeBytes)}"
        : "Run a conversion to see the real output";

    public string PreviewSavedText => Result != null
        ? Formatting.FormatSaved(Result.BytesSaved, Result.CompressionPercent)
        : string.Empty;

    public bool PreviewSavedPositive => Result != null && Result.BytesSaved >= 0;
    public bool PreviewSavedNegative => Result != null && Result.BytesSaved < 0;

    public string PreviewMetaText => Result != null
        ? $"{Result.OutputFormat.DisplayName()} · Quality {Result.Quality} · {Result.OutputFileName}"
        : string.Empty;

    public bool IsCompleted => Status == QueueItemStatus.Completed && Result != null;
    public bool IsFailureState => Status is QueueItemStatus.Invalid or QueueItemStatus.Failed;
    public bool NeedsBeforePreview => IsDecodable && _beforePreview == null;
    public bool NeedsAfterPreview => Result != null && _afterPreview == null && File.Exists(Result.OutputPath);

    public void ApplyProbe(ImageProbeResult probe, ImageSource? thumbnail)
    {
        IsProbed = true;
        OriginalSizeBytes = probe.FileSizeBytes;

        if (probe.IsValid)
        {
            IsDecodable = true;
            InputFormat = probe.ActualFormat ?? InputFormat;
            Width = probe.Width;
            Height = probe.Height;
            ErrorMessage = null;
            Status = QueueItemStatus.Queued;
            if (thumbnail != null)
            {
                Thumbnail = thumbnail;
            }
        }
        else
        {
            IsDecodable = false;
            if (probe.ExtensionFormat.HasValue)
            {
                InputFormat = probe.ExtensionFormat.Value;
            }

            ErrorMessage = probe.ErrorMessage ?? "Not a valid image file or the file is corrupt.";
            Status = QueueItemStatus.Invalid;
        }

        OnPropertyChanged(nameof(InputFormatText));
        OnPropertyChanged(nameof(OriginalSizeText));
        OnPropertyChanged(nameof(DimensionsText));
        OnPropertyChanged(nameof(PreviewBeforeInfo));
        OnPropertyChanged(nameof(SizeColumnText));
        OnPropertyChanged(nameof(ErrorTooltip));
        OnPropertyChanged(nameof(IsCompleted));
        OnPropertyChanged(nameof(IsFailureState));
    }

    public void SetOutputFormat(ImageFormat format)
    {
        OutputFormat = format;
    }

    public void SetEstimate(long estimatedBytes)
    {
        _estimatedOutputBytes = Math.Max(0, estimatedBytes);
        OnPropertyChanged(nameof(SizeColumnText));
    }

    public void ResetForProcessing()
    {
        Result = null;
        _beforePreview = null;
        _afterPreview = null;
        ErrorMessage = null;
        Progress = 0;
        if (!IsDecodable)
        {
            Status = QueueItemStatus.Invalid;
            return;
        }

        if (!IsProbed)
        {
            // The batch will attempt to decode it; a corrupt file is reported as Failed.
            IsDecodable = true;
        }

        Status = QueueItemStatus.Queued;
        OnPropertyChanged(nameof(BeforeImage));
        OnPropertyChanged(nameof(AfterImage));
        OnPropertyChanged(nameof(HasAfterImage));
        OnPropertyChanged(nameof(SizeColumnText));
        NotifyResultDependents();
    }

    public void MarkProcessing(double percent)
    {
        if (Status is QueueItemStatus.Completed or QueueItemStatus.Failed or QueueItemStatus.Cancelled)
        {
            return;
        }

        if (!IsDecodable && IsProbed)
        {
            return;
        }

        Progress = percent;
        if (Status != QueueItemStatus.Processing)
        {
            Status = QueueItemStatus.Processing;
        }
    }

    public void ApplyResult(ImageProcessingResult result)
    {
        Result = result;
        OutputFormat = result.OutputFormat;
        Progress = 100;
        ErrorMessage = null;
        IsDecodable = true;
        Status = QueueItemStatus.Completed;
        OnPropertyChanged(nameof(SizeColumnText));
    }

    public void MarkFailed(string message)
    {
        ErrorMessage = message;
        Status = QueueItemStatus.Failed;
        Progress = 100;
        OnPropertyChanged(nameof(SizeColumnText));
    }

    public void MarkCancelled()
    {
        if (Status is QueueItemStatus.Queued or QueueItemStatus.Processing)
        {
            Status = QueueItemStatus.Cancelled;
            Progress = 0;
            OnPropertyChanged(nameof(SizeColumnText));
        }
    }

    public void MarkInvalid(string message)
    {
        IsDecodable = false;
        IsProbed = true;
        ErrorMessage = message;
        Status = QueueItemStatus.Invalid;
        OnPropertyChanged(nameof(SizeColumnText));
    }

    public void SetBeforePreview(ImageSource image)
    {
        _beforePreview = image;
        OnPropertyChanged(nameof(BeforeImage));
    }

    public void SetAfterPreview(ImageProcessingResult expectedResult, ImageSource image)
    {
        if (!ReferenceEquals(Result, expectedResult))
        {
            return;
        }

        _afterPreview = image;
        OnPropertyChanged(nameof(AfterImage));
        OnPropertyChanged(nameof(HasAfterImage));
    }

    private void NotifyStatusDependents()
    {
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(SizeColumnText));
        OnPropertyChanged(nameof(IsCompleted));
        OnPropertyChanged(nameof(IsFailureState));
        OnPropertyChanged(nameof(ErrorTooltip));
        OnPropertyChanged(nameof(PreviewAfterInfo));
        OnPropertyChanged(nameof(PreviewSavedText));
        OnPropertyChanged(nameof(PreviewSavedPositive));
        OnPropertyChanged(nameof(PreviewSavedNegative));
        OnPropertyChanged(nameof(PreviewMetaText));
    }

    private void NotifyResultDependents()
    {
        OnPropertyChanged(nameof(PreviewAfterInfo));
        OnPropertyChanged(nameof(PreviewSavedText));
        OnPropertyChanged(nameof(PreviewSavedPositive));
        OnPropertyChanged(nameof(PreviewSavedNegative));
        OnPropertyChanged(nameof(PreviewMetaText));
        OnPropertyChanged(nameof(IsCompleted));
    }
}
