using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows.Media;
using System.Windows.Threading;
using PixWright.Core;
using PixWright.Core.Imaging;
using PixWright.Core.Models;
using PixWright.Core.Monetization;
using PixWright.Core.Services;
using PixWright.Core.Utilities;
using PixWright.Services;

namespace PixWright.ViewModels;

public sealed record ImportOutcome(int AddedCount, int InvalidCount, int UnsupportedCount, int WarningCount, int DuplicateCount);

public sealed class MainViewModel : ObservableObject
{
    private readonly AppServices _services;
    private readonly SettingsService _settings;
    private readonly IImportService _import;
    private readonly IBatchImageProcessor _batch;
    private readonly SemaphoreSlim _thumbnailGate = new(4);
    private readonly DispatcherTimer _saveTimer;

    private CancellationTokenSource? _cts;
    private bool _suppressPersist;
    private bool _syncingDimensions;
    private bool _isProcessing;
    private bool _isCancelling;
    private bool _isImporting;
    private int _importOperations;

    private ImageFormat _outputFormat = ImageFormat.Jpg;
    private int _quality = 80;
    private bool _resizeEnabled;
    private ResizeMode _resizeMode = ResizeMode.Preset;
    private ResizePreset _selectedPreset = ResizePreset.FullHd;
    private string _widthText = string.Empty;
    private string _heightText = string.Empty;
    private string _percentText = "100";
    private bool _preserveAspectRatio = true;
    private bool _allowUpscaling;
    private string _outputFolder = AppPaths.DefaultOutputFolder;
    private string _backgroundHex = "#FFFFFF";
    private Brush _backgroundBrush = Brushes.White;
    private double _overallProgress;
    private string _statusMessage = "Add images to get started. Everything is processed locally on this PC.";
    private bool _hasCompletedResult;

    public MainViewModel(AppServices services)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _settings = services.Settings;
        _import = services.Import;
        _batch = services.Batch;

        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            SavePanelSettingsNow();
        };

        ApplySettingsInternal(_settings.Current);
    }

    public ObservableCollection<QueueItemViewModel> Items { get; } = [];
    public SettingsService Settings => _settings;
    public EntitlementService Entitlement => _services.Entitlement;

    public event EventHandler? QueueChanged;
    public event EventHandler? ProcessingStateChanged;
    public event EventHandler<BatchSummary?>? ProcessingCompleted;

    public bool HasCompletedResult
    {
        get => _hasCompletedResult;
        private set => SetProperty(ref _hasCompletedResult, value);
    }

    public ImageFormat OutputFormat
    {
        get => _outputFormat;
        set
        {
            if (!SetProperty(ref _outputFormat, value))
            {
                return;
            }

            foreach (var item in Items)
            {
                item.SetOutputFormat(value);
            }

            OnPropertyChanged(nameof(NeedsBackgroundColor));
            PersistAndRefresh();
        }
    }

    public int Quality
    {
        get => _quality;
        set
        {
            int clamped = Math.Clamp(value, 1, 100);
            if (!SetProperty(ref _quality, clamped))
            {
                return;
            }

            OnPropertyChanged(nameof(QualityLabel));
            PersistAndRefresh();
        }
    }

    public string QualityLabel => Quality.ToString(CultureInfo.InvariantCulture);

    public string OutputFormatDescription => OutputFormat.Description();
    public bool NeedsBackgroundColor => OutputFormat is ImageFormat.Jpg or ImageFormat.Bmp;

    public bool ResizeEnabled
    {
        get => _resizeEnabled;
        set
        {
            if (!SetProperty(ref _resizeEnabled, value))
            {
                return;
            }

            OnPropertyChanged(nameof(IsDimensionsMode));
            OnPropertyChanged(nameof(IsPercentageMode));
            OnPropertyChanged(nameof(IsPresetMode));
            if (value && ResizeMode == ResizeMode.Dimensions)
            {
                EnsureDimensionDefaults();
            }

            PersistAndRefresh();
        }
    }

    public ResizeMode ResizeMode
    {
        get => _resizeMode;
        set
        {
            if (value == ResizeMode.None)
            {
                value = ResizeMode.Preset;
            }

            if (!SetProperty(ref _resizeMode, value))
            {
                return;
            }

            OnPropertyChanged(nameof(IsDimensionsMode));
            OnPropertyChanged(nameof(IsPercentageMode));
            OnPropertyChanged(nameof(IsPresetMode));
            if (value == ResizeMode.Dimensions)
            {
                EnsureDimensionDefaults();
            }

            PersistAndRefresh();
        }
    }

    public bool IsDimensionsMode => ResizeEnabled && ResizeMode == ResizeMode.Dimensions;
    public bool IsPercentageMode => ResizeEnabled && ResizeMode == ResizeMode.Percentage;
    public bool IsPresetMode => ResizeEnabled && ResizeMode == ResizeMode.Preset;

    public ResizePreset SelectedPreset
    {
        get => _selectedPreset;
        set
        {
            if (!SetProperty(ref _selectedPreset, value))
            {
                return;
            }

            PersistAndRefresh();
        }
    }

    public string WidthText
    {
        get => _widthText;
        set
        {
            if (!SetProperty(ref _widthText, value ?? string.Empty))
            {
                return;
            }

            SyncDimensionsFrom(true);
            PersistAndRefresh();
        }
    }

    public string HeightText
    {
        get => _heightText;
        set
        {
            if (!SetProperty(ref _heightText, value ?? string.Empty))
            {
                return;
            }

            SyncDimensionsFrom(false);
            PersistAndRefresh();
        }
    }

    public string PercentText
    {
        get => _percentText;
        set
        {
            if (!SetProperty(ref _percentText, value ?? string.Empty))
            {
                return;
            }

            PersistAndRefresh();
        }
    }

    public bool PreserveAspectRatio
    {
        get => _preserveAspectRatio;
        set
        {
            if (!SetProperty(ref _preserveAspectRatio, value))
            {
                return;
            }

            if (value && ResizeMode == ResizeMode.Dimensions)
            {
                var reference = GetReferenceDimensions();
                if (reference != null)
                {
                    if (TryParsePositiveInt(WidthText, out _))
                    {
                        SyncDimensionsFrom(true);
                    }
                    else if (TryParsePositiveInt(HeightText, out _))
                    {
                        SyncDimensionsFrom(false);
                    }
                }
            }

            PersistAndRefresh();
        }
    }

    public bool AllowUpscaling
    {
        get => _allowUpscaling;
        set
        {
            if (SetProperty(ref _allowUpscaling, value))
            {
                PersistAndRefresh();
            }
        }
    }

    public string OutputFolder
    {
        get => _outputFolder;
        set
        {
            string cleaned = string.IsNullOrWhiteSpace(value) ? AppPaths.DefaultOutputFolder : value.Trim();
            if (SetProperty(ref _outputFolder, cleaned))
            {
                PersistPanelSettings();
            }
        }
    }

    public string BackgroundHex
    {
        get => _backgroundHex;
        set
        {
            string normalized = AppSettings.IsValidHexColor(value) ? value.ToUpperInvariant() : "#FFFFFF";
            if (!SetProperty(ref _backgroundHex, normalized))
            {
                return;
            }

            _backgroundBrush = CreateBrush(normalized);
            OnPropertyChanged(nameof(BackgroundBrush));
            OnPropertyChanged(nameof(BackgroundLabel));
            PersistPanelSettings();
        }
    }

    public Brush BackgroundBrush => _backgroundBrush;
    public string BackgroundLabel => BackgroundHex;

    public bool IsProcessing
    {
        get => _isProcessing;
        private set
        {
            if (SetProperty(ref _isProcessing, value))
            {
                OnPropertyChanged(nameof(CanConvert));
                OnPropertyChanged(nameof(CanCancel));
                OnPropertyChanged(nameof(ConvertButtonText));
                OnPropertyChanged(nameof(CanEditQueue));
                ProcessingStateChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public bool IsCancelling
    {
        get => _isCancelling;
        private set
        {
            if (SetProperty(ref _isCancelling, value))
            {
                OnPropertyChanged(nameof(CancelButtonText));
                OnPropertyChanged(nameof(CanCancel));
            }
        }
    }

    public bool IsImporting
    {
        get => _isImporting;
        private set
        {
            if (SetProperty(ref _isImporting, value))
            {
                OnPropertyChanged(nameof(CanConvert));
            }
        }
    }

    public bool CanEditQueue => !IsProcessing;
    public bool CanConvert => Items.Count > 0 && !IsProcessing && !IsImporting;
    public bool CanCancel => IsProcessing && !IsCancelling;
    public string CancelButtonText => IsCancelling ? "Cancelling…" : "Cancel";
    public bool HasItems => Items.Count > 0;
    public int ItemCount => Items.Count;
    public int ValidCount => Items.Count(i => i.IsDecodable);
    public bool AllSelectedCompletedPreviewable => HasCompletedResult;

    public string ConvertButtonText
    {
        get
        {
            if (IsProcessing)
            {
                return "Converting…";
            }

            if (Items.Count == 0)
            {
                return "Convert images";
            }

            return Items.Count == 1 ? "Convert image" : $"Convert {Items.Count} images";
        }
    }

    public string QueueSummaryText
    {
        get
        {
            if (Items.Count == 0)
            {
                return string.Empty;
            }

            long bytes = Items.Sum(i => i.OriginalSizeBytes);
            return $"{Items.Count} image{(Items.Count == 1 ? "" : "s")} · {Formatting.FormatBytes(bytes)}";
        }
    }

    public double OverallProgress
    {
        get => _overallProgress;
        private set => SetProperty(ref _overallProgress, Math.Clamp(value, 0, 100));
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public string ResizeHint
    {
        get
        {
            try
            {
                if (!ResizeEnabled)
                {
                    return "Original dimensions are kept.";
                }

                if (!TryBuildOptions(out var options, out string? error))
                {
                    return error ?? "Check the resize settings.";
                }

                var reference = GetReferenceDimensions();
                if (reference == null)
                {
                    return options.ResizeMode switch
                    {
                        ResizeMode.Preset => $"{ResizePresets.Get(options.Preset).Description}",
                        ResizeMode.Percentage => "Scale to " + options.ScalePercent.ToString("0.##", CultureInfo.InvariantCulture) + "% of original size",
                        _ => "Enter target dimensions"
                    };
                }

                var (tw, th) = ResizeCalculator.Compute(reference.Value.Width, reference.Value.Height, options);
                if (tw == reference.Value.Width && th == reference.Value.Height)
                {
                    return options.ResizeMode == ResizeMode.Dimensions && !options.AllowUpscaling
                        ? $"{reference.Value.Width} × {reference.Value.Height} — no upscaling"
                        : $"{reference.Value.Width} × {reference.Value.Height} — unchanged";
                }

                return $"{reference.Value.Width} × {reference.Value.Height}  →  {tw} × {th}";
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }
    }

    public void NotifyResizeHintChanged() => OnPropertyChanged(nameof(ResizeHint));

    public bool TryGetOptions(out ImageProcessingOptions options, out string? error) => TryBuildOptions(out options, out error);

    private bool TryBuildOptions(out ImageProcessingOptions options, out string? error)
    {
        error = null;
        options = new ImageProcessingOptions
        {
            OutputFormat = OutputFormat,
            Quality = Quality,
            PreserveAspectRatio = PreserveAspectRatio,
            AllowUpscaling = AllowUpscaling,
            BackgroundHex = BackgroundHex,
            ResizeMode = ResizeMode.None
        };

        if (!ResizeEnabled)
        {
            return true;
        }

        switch (ResizeMode)
        {
            case ResizeMode.Preset:
                options = options with { ResizeMode = ResizeMode.Preset, Preset = SelectedPreset };
                break;

            case ResizeMode.Percentage:
            {
                if (!TryParsePercent(PercentText, out double percent) || percent <= 0 || percent > 1000)
                {
                    error = "Enter a resize percentage between 1 and 1000.";
                    return false;
                }

                options = options with { ResizeMode = ResizeMode.Percentage, ScalePercent = percent };
                break;
            }

            case ResizeMode.Dimensions:
            {
                bool hasW = !string.IsNullOrWhiteSpace(WidthText);
                bool hasH = !string.IsNullOrWhiteSpace(HeightText);
                if (!hasW && !hasH)
                {
                    error = "Enter a target width or height, or turn resizing off.";
                    return false;
                }

                int? w = null;
                int? h = null;

                if (hasW)
                {
                    if (!TryParseDimension(WidthText, out int parsedW))
                    {
                        error = $"Width must be a whole number between 1 and {ImageProcessingOptions.MaxDimension.ToString("N0", CultureInfo.InvariantCulture)}.";
                        return false;
                    }

                    w = parsedW;
                }

                if (hasH)
                {
                    if (!TryParseDimension(HeightText, out int parsedH))
                    {
                        error = $"Height must be a whole number between 1 and {ImageProcessingOptions.MaxDimension.ToString("N0", CultureInfo.InvariantCulture)}.";
                        return false;
                    }

                    h = parsedH;
                }

                options = options with
                {
                    ResizeMode = ResizeMode.Dimensions,
                    TargetWidth = w,
                    TargetHeight = h,
                    PreserveAspectRatio = PreserveAspectRatio
                };
                break;
            }

            default:
                error = "Choose a resize method.";
                return false;
        }

        var reference = GetReferenceDimensions();
        if (reference != null)
        {
            try
            {
                ResizeCalculator.Compute(reference.Value.Width, reference.Value.Height, options);
            }
            catch (ImageProcessingException ex)
            {
                error = ex.Message;
                return false;
            }
        }

        return true;
    }

    private (int Width, int Height)? GetReferenceDimensions()
    {
        var first = Items.FirstOrDefault(i => i.IsDecodable && i.Width > 0 && i.Height > 0);
        return first == null ? null : (first.Width, first.Height);
    }

    private void EnsureDimensionDefaults()
    {
        if (!string.IsNullOrWhiteSpace(WidthText) || !string.IsNullOrWhiteSpace(HeightText))
        {
            return;
        }

        var reference = GetReferenceDimensions();
        if (reference == null)
        {
            return;
        }

        _syncingDimensions = true;
        try
        {
            WidthText = reference.Value.Width.ToString(CultureInfo.InvariantCulture);
            HeightText = reference.Value.Height.ToString(CultureInfo.InvariantCulture);
        }
        finally
        {
            _syncingDimensions = false;
        }
    }

    private void SyncDimensionsFrom(bool widthChanged)
    {
        if (_syncingDimensions || _suppressPersist || !PreserveAspectRatio || ResizeMode != ResizeMode.Dimensions)
        {
            return;
        }

        var reference = GetReferenceDimensions();
        if (reference == null)
        {
            return;
        }

        _syncingDimensions = true;
        try
        {
            if (widthChanged)
            {
                if (TryParseDimension(WidthText, out int width))
                {
                    int height = Math.Max(1, (int)Math.Round((double)width * reference.Value.Height / reference.Value.Width, MidpointRounding.AwayFromZero));
                    height = Math.Min(height, ImageProcessingOptions.MaxDimension);
                    string newHeight = height.ToString(CultureInfo.InvariantCulture);
                    if (HeightText != newHeight)
                    {
                        _heightText = newHeight;
                        OnPropertyChanged(nameof(HeightText));
                    }
                }
            }
            else
            {
                if (TryParseDimension(HeightText, out int height))
                {
                    int width = Math.Max(1, (int)Math.Round((double)height * reference.Value.Width / reference.Value.Height, MidpointRounding.AwayFromZero));
                    width = Math.Min(width, ImageProcessingOptions.MaxDimension);
                    string newWidth = width.ToString(CultureInfo.InvariantCulture);
                    if (WidthText != newWidth)
                    {
                        _widthText = newWidth;
                        OnPropertyChanged(nameof(WidthText));
                    }
                }
            }
        }
        finally
        {
            _syncingDimensions = false;
        }
    }

    public void ApplySettings(AppSettings settings)
    {
        ApplySettingsInternal(settings);
        RefreshAllEstimates();
        SavePanelSettingsNow();
        NotifyQueueMeta();
    }

    private void ApplySettingsInternal(AppSettings settings)
    {
        _suppressPersist = true;
        try
        {
            _outputFormat = settings.DefaultFormat;
            _quality = Math.Clamp(settings.DefaultQuality, 1, 100);
            _resizeEnabled = settings.ResizeEnabled;
            _resizeMode = settings.ResizeMode == ResizeMode.None ? ResizeMode.Preset : settings.ResizeMode;
            _selectedPreset = settings.ResizePreset;
            _widthText = settings.TargetWidth?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
            _heightText = settings.TargetHeight?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
            _percentText = settings.ScalePercent.ToString("0.##", CultureInfo.InvariantCulture);
            _preserveAspectRatio = settings.PreserveAspectRatio;
            _allowUpscaling = settings.AllowUpscaling;
            _outputFolder = settings.OutputFolder;
            _backgroundHex = settings.BackgroundHex;
            _backgroundBrush = CreateBrush(_backgroundHex);

            foreach (var item in Items)
            {
                item.SetOutputFormat(_outputFormat);
            }

            OnPropertyChanged(string.Empty);
        }
        finally
        {
            _suppressPersist = false;
        }
    }

    private void PersistAndRefresh()
    {
        PersistPanelSettings();
        RefreshAllEstimates();
    }

    private void PersistPanelSettings()
    {
        if (_suppressPersist)
        {
            return;
        }

        var s = _settings.Current;
        s.DefaultFormat = OutputFormat;
        s.DefaultQuality = Quality;
        s.ResizeEnabled = ResizeEnabled;
        s.ResizeMode = ResizeMode;
        s.ResizePreset = SelectedPreset;
        s.TargetWidth = TryParseDimension(WidthText, out int w) ? w : null;
        s.TargetHeight = TryParseDimension(HeightText, out int h) ? h : null;
        s.ScalePercent = TryParsePercent(PercentText, out double p) && p > 0 ? p : 100;
        s.PreserveAspectRatio = PreserveAspectRatio;
        s.AllowUpscaling = AllowUpscaling;
        s.OutputFolder = OutputFolder;
        s.BackgroundHex = BackgroundHex;
        s.DefaultResize = ResizeEnabled
            ? ResizeMode == ResizeMode.Preset && SelectedPreset is ResizePreset.Hd or ResizePreset.FullHd or ResizePreset.Uhd
                ? SelectedPreset switch
                {
                    ResizePreset.Hd => DefaultResizeBehavior.Hd,
                    ResizePreset.FullHd => DefaultResizeBehavior.FullHd,
                    _ => DefaultResizeBehavior.Uhd
                }
                : DefaultResizeBehavior.Custom
            : DefaultResizeBehavior.Original;

        ScheduleSave();
    }

    private void ScheduleSave()
    {
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    public void FlushSettings()
    {
        _saveTimer.Stop();
        SavePanelSettingsNow();
    }

    private void SavePanelSettingsNow()
    {
        try
        {
            _settings.Save();
        }
        catch (Exception ex)
        {
            LogService.Error("Could not save settings", ex);
            StatusMessage = "Settings could not be saved: " + ex.Message;
        }
    }

    private void RefreshAllEstimates()
    {
        bool valid = TryBuildOptions(out var options, out _);
        foreach (var item in Items)
        {
            if (!valid || !item.IsDecodable || item.Width <= 0 || item.Height <= 0)
            {
                item.SetEstimate(0);
                continue;
            }

            try
            {
                var (tw, th) = ResizeCalculator.Compute(item.Width, item.Height, options);
                long estimate = SizeEstimator.Estimate(item.OriginalSizeBytes, item.Width, item.Height, tw, th, options.OutputFormat, options.Quality);
                item.SetEstimate(estimate);
            }
            catch
            {
                item.SetEstimate(0);
            }
        }

        OnPropertyChanged(nameof(ResizeHint));
        OnPropertyChanged(nameof(OutputFormatDescription));
        OnPropertyChanged(nameof(NeedsBackgroundColor));
    }

    public async Task<ImportOutcome> AddPathsAsync(IEnumerable<string> rawPaths)
    {
        ImportExpansion expansion = _import.ExpandPaths(rawPaths, _settings.Current.IncludeSubfoldersOnAddFolder);
        var existing = new HashSet<string>(Items.Select(i => i.InputPath), StringComparer.OrdinalIgnoreCase);
        var added = new List<QueueItemViewModel>();

        foreach (string file in expansion.Files)
        {
            if (!existing.Add(file))
            {
                continue;
            }

            long size = 0;
            try
            {
                var info = new FileInfo(file);
                if (info.Exists)
                {
                    size = info.Length;
                }
            }
            catch
            {
                // Leave size at zero; probing reports the actual error.
            }

            ImageFormat extFormat = ImageFormatExtensions.TryFromExtension(file, out var parsed) ? parsed : ImageFormat.Jpg;
            var item = new QueueItemViewModel(file, extFormat, size, OutputFormat);
            Items.Add(item);
            added.Add(item);
        }

        int duplicates = expansion.Files.Count - added.Count;
        int invalid = 0;

        if (added.Count > 0)
        {
            _importOperations++;
            IsImporting = true;
            StatusMessage = added.Count == 1 ? $"Reading {added[0].FileName}…" : $"Reading {added.Count} images…";
            NotifyQueueMeta();

            try
            {
                var tasks = added.Select(InitializeItemAsync).ToArray();
                await Task.WhenAll(tasks);
            }
            finally
            {
                _importOperations--;
                IsImporting = _importOperations > 0;
            }

            invalid = added.Count(i => i.Status == QueueItemStatus.Invalid);
            if (ResizeMode == ResizeMode.Dimensions)
            {
                EnsureDimensionDefaults();
            }

            RefreshAllEstimates();
            NotifyQueueMeta();

            var parts = new List<string> { $"Added {added.Count} image{(added.Count == 1 ? "" : "s")}" };
            if (invalid > 0)
            {
                parts.Add($"{invalid} not a valid image");
            }

            if (expansion.UnsupportedFileCount > 0)
            {
                parts.Add($"{expansion.UnsupportedFileCount} unsupported file{(expansion.UnsupportedFileCount == 1 ? "" : "s")} skipped");
            }

            if (expansion.Warnings.Count > 0)
            {
                parts.Add($"{expansion.Warnings.Count} path{(expansion.Warnings.Count == 1 ? "" : "s")} skipped");
            }

            StatusMessage = string.Join(" · ", parts) + ".";
            QueueChanged?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            var parts = new List<string>();
            if (duplicates > 0)
            {
                parts.Add(duplicates == 1 ? "That image is already in the queue" : "Those images are already in the queue");
            }

            if (expansion.UnsupportedFileCount > 0)
            {
                parts.Add($"{expansion.UnsupportedFileCount} unsupported file{(expansion.UnsupportedFileCount == 1 ? "" : "s")} skipped");
            }

            if (expansion.Warnings.Count > 0)
            {
                parts.Add("Some paths could not be found");
            }

            StatusMessage = parts.Count > 0 ? string.Join(" · ", parts) + "." : "No images were added to the queue.";
        }

        OnPropertyChanged(nameof(ResizeHint));
        return new ImportOutcome(added.Count, invalid, expansion.UnsupportedFileCount, expansion.Warnings.Count, duplicates);
    }

    private async Task InitializeItemAsync(QueueItemViewModel item)
    {
        await _thumbnailGate.WaitAsync();
        try
        {
            var result = await Task.Run(() =>
            {
                ImageProbeResult probe = ImageProbe.Probe(item.InputPath);
                byte[]? thumbnailBytes = probe.IsValid
                    ? ThumbnailGenerator.TryCreateThumbnailPng(item.InputPath, 144)
                    : null;
                return (Probe: probe, ThumbnailBytes: thumbnailBytes);
            });

            var thumbnail = ImageUtil.BitmapFromBytes(result.ThumbnailBytes);
            item.ApplyProbe(result.Probe, thumbnail);
        }
        catch (Exception ex)
        {
            LogService.Error("Image import failed for " + item.FileName, ex);
            item.ApplyProbe(new ImageProbeResult(false, 0, 0, null, item.InputFormat, item.OriginalSizeBytes, "Unexpected error while reading this file."), null);
        }
        finally
        {
            _thumbnailGate.Release();
        }
    }

    public int RemoveItems(IEnumerable<QueueItemViewModel> items)
    {
        if (IsProcessing || IsImporting)
        {
            return 0;
        }

        int removed = 0;
        foreach (var item in items.Distinct().ToList())
        {
            if (Items.Remove(item))
            {
                removed++;
            }
        }

        if (removed > 0)
        {
            RefreshAllEstimates();
            NotifyQueueMeta();
            StatusMessage = removed == 1
                ? "Removed 1 image from the queue. The original file was not touched."
                : $"Removed {removed} images from the queue. Original files were not touched.";
            QueueChanged?.Invoke(this, EventArgs.Empty);
        }

        return removed;
    }

    public void ClearQueue()
    {
        if (IsProcessing || IsImporting || Items.Count == 0)
        {
            return;
        }

        Items.Clear();
        OverallProgress = 0;
        HasCompletedResult = false;
        RefreshAllEstimates();
        NotifyQueueMeta();
        StatusMessage = "Queue cleared. Original files were not touched.";
        QueueChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task ConvertAsync()
    {
        if (IsProcessing || IsImporting || Items.Count == 0)
        {
            return;
        }

        if (!TryBuildOptions(out var options, out string? error))
        {
            StatusMessage = error ?? "Check your settings.";
            return;
        }

        string outputDir = string.IsNullOrWhiteSpace(OutputFolder) ? AppPaths.DefaultOutputFolder : OutputFolder.Trim();

        foreach (var item in Items)
        {
            item.ResetForProcessing();
        }

        HasCompletedResult = false;
        IsCancelling = false;
        IsProcessing = true;
        OverallProgress = 0;
        StatusMessage = $"Preparing {Items.Count} image{(Items.Count == 1 ? "" : "s")}…";

        _cts = new CancellationTokenSource();
        CancellationToken token = _cts.Token;
        var batchItems = Items
            .Select(i => new BatchItem(i.InputPath, !i.IsDecodable, i.ErrorMessage))
            .ToList();
        var progress = new Progress<BatchProgress>(OnBatchProgress);

        BatchSummary? summary = null;
        string? fatalError = null;

        try
        {
            summary = await Task.Run(() => _batch.Process(batchItems, options, outputDir, token, progress));
        }
        catch (ImageProcessingException ex)
        {
            fatalError = ex.Message;
        }
        catch (Exception ex)
        {
            LogService.Error("Unexpected batch processing error", ex);
            fatalError = "Unexpected error while processing the images. No original files were modified.";
        }
        finally
        {
            _cts.Dispose();
            _cts = null;
        }

        if (summary != null)
        {
            ReconcileFinalResults(summary);
            foreach (var item in Items)
            {
                item.MarkCancelled();
            }

            OverallProgress = summary.WasCancelled ? OverallProgress : 100;
            StatusMessage = BuildSummaryMessage(summary);
        }
        else
        {
            string message = fatalError ?? "The images could not be processed.";
            foreach (var item in Items)
            {
                if (item.IsDecodable && item.Status is QueueItemStatus.Queued or QueueItemStatus.Processing)
                {
                    item.MarkFailed(message);
                }
            }

            OverallProgress = 0;
            StatusMessage = message;
        }

        IsCancelling = false;
        IsProcessing = false;
        HasCompletedResult = Items.Any(i => i.IsCompleted);
        RefreshAllEstimates();
        NotifyQueueMeta();
        ProcessingCompleted?.Invoke(this, summary);
    }

    public void CancelProcessing()
    {
        if (!IsProcessing || _cts == null || IsCancelling)
        {
            return;
        }

        IsCancelling = true;
        StatusMessage = "Cancelling — finishing the current step…";
        _cts.Cancel();
    }

    private void OnBatchProgress(BatchProgress progress)
    {
        if (progress.ItemIndex < 0 || progress.ItemIndex >= Items.Count)
        {
            return;
        }

        QueueItemViewModel item = Items[progress.ItemIndex];
        if (!string.Equals(item.InputPath, progress.InputPath, StringComparison.OrdinalIgnoreCase))
        {
            var match = Items.FirstOrDefault(i => string.Equals(i.InputPath, progress.InputPath, StringComparison.OrdinalIgnoreCase));
            if (match != null)
            {
                item = match;
            }
        }

        OverallProgress = progress.OverallFraction * 100;

        if (progress.Result != null)
        {
            item.ApplyResult(progress.Result);
            double percent = progress.OverallFraction * 100;
            StatusMessage = $"Converting {Math.Min(progress.ItemIndex + 1, progress.TotalItems)} of {progress.TotalItems} — {item.FileName}";
            return;
        }

        if (!string.IsNullOrWhiteSpace(progress.ErrorMessage))
        {
            if (!item.IsFailureState)
            {
                item.MarkFailed(progress.ErrorMessage!);
            }

            StatusMessage = $"Skipped {item.FileName}: {progress.ErrorMessage}";
            return;
        }

        if (item.IsDecodable && !item.IsFailureState)
        {
            item.MarkProcessing(progress.ItemFraction * 100);
        }

        StatusMessage = $"Converting {Math.Min(progress.ItemIndex + 1, progress.TotalItems)} of {progress.TotalItems} — {item.FileName}";
    }

    private void ReconcileFinalResults(BatchSummary summary)
    {
        var byPath = Items.ToDictionary(i => i.InputPath, StringComparer.OrdinalIgnoreCase);

        foreach (var result in summary.Results)
        {
            if (byPath.TryGetValue(result.InputPath, out var item))
            {
                if (item.Result == null || !string.Equals(item.Result.OutputPath, result.OutputPath, StringComparison.OrdinalIgnoreCase))
                {
                    item.ApplyResult(result);
                }
            }
        }

        foreach (var error in summary.Errors)
        {
            if (byPath.TryGetValue(error.InputPath, out var item))
            {
                if (!item.IsDecodable)
                {
                    item.MarkInvalid(error.Message);
                }
                else if (item.Status != QueueItemStatus.Completed)
                {
                    item.MarkFailed(error.Message);
                }
            }
        }
    }

    private static string BuildSummaryMessage(BatchSummary summary)
    {
        if (summary.WasCancelled)
        {
            return $"Cancelled — {summary.CompletedCount} of {summary.TotalItems} image{(summary.TotalItems == 1 ? "" : "s")} processed. Completed files were kept.";
        }

        string saved = Formatting.FormatSaved(summary.TotalSavedBytes, summary.OverallCompressionPercent);
        if (summary.CompletedCount == 0)
        {
            return summary.FailedCount > 0
                ? $"No images were converted — {summary.FailedCount} skipped. Hover over a failed image to see why."
                : "No images were converted.";
        }

        string converted = $"{summary.CompletedCount} image{(summary.CompletedCount == 1 ? "" : "s")} converted";
        if (summary.FailedCount > 0)
        {
            return $"{converted} · {summary.FailedCount} skipped with errors · {saved}";
        }

        return $"{converted} · {saved}";
    }

    public async Task EnsurePreviewsAsync(QueueItemViewModel? item)
    {
        if (item == null)
        {
            return;
        }

        try
        {
            if (item.NeedsBeforePreview)
            {
                string path = item.InputPath;
                byte[]? bytes = await Task.Run(() => ThumbnailGenerator.TryCreateThumbnailPng(path, 440));
                var image = ImageUtil.BitmapFromBytes(bytes);
                if (image != null)
                {
                    item.SetBeforePreview(image);
                }
            }

            if (item.NeedsAfterPreview)
            {
                var expected = item.Result;
                if (expected != null)
                {
                    string output = expected.OutputPath;
                    byte[]? bytes = await Task.Run(() => ThumbnailGenerator.TryCreateThumbnailPng(output, 440));
                    var image = ImageUtil.BitmapFromBytes(bytes);
                    if (image != null)
                    {
                        item.SetAfterPreview(expected, image);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            LogService.Warn("Preview generation failed: " + ex.Message);
        }
    }

    private void NotifyQueueMeta()
    {
        OnPropertyChanged(nameof(ItemCount));
        OnPropertyChanged(nameof(ValidCount));
        OnPropertyChanged(nameof(HasItems));
        OnPropertyChanged(nameof(CanConvert));
        OnPropertyChanged(nameof(CanCancel));
        OnPropertyChanged(nameof(ConvertButtonText));
        OnPropertyChanged(nameof(QueueSummaryText));
        OnPropertyChanged(nameof(ResizeHint));
    }

    public void RaiseQueueState()
    {
        NotifyQueueMeta();
        OnPropertyChanged(nameof(CanCancel));
    }

    private static Brush CreateBrush(string hex)
    {
        try
        {
            var color = (Color)ColorConverter.ConvertFromString(hex);
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }
        catch
        {
            return Brushes.White;
        }
    }

    private static bool TryParseDimension(string? text, out int value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string trimmed = text.Trim();
        if (!int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) &&
            !int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.CurrentCulture, out value))
        {
            return false;
        }

        return value >= 1 && value <= ImageProcessingOptions.MaxDimension;
    }

    private static bool TryParsePositiveInt(string? text, out int value) => TryParseDimension(text, out value);

    private static bool TryParsePercent(string? text, out double value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string normalized = text.Trim().Replace(',', '.');
        return double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
