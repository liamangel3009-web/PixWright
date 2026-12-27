using System.Globalization;
using PixWright.Core.Models;

namespace PixWright.ViewModels;

public sealed class SettingsDraft : ObservableObject
{
    private ThemeMode _theme = ThemeMode.Light;
    private ImageFormat _defaultFormat = ImageFormat.Jpg;
    private int _defaultQuality = 80;
    private DefaultResizeBehavior _defaultResize = DefaultResizeBehavior.Original;
    private bool _preserveAspectRatio = true;
    private bool _allowUpscaling;
    private string _outputFolder = string.Empty;

    public static SettingsDraft From(AppSettings settings) => new()
    {
        _theme = settings.Theme,
        _defaultFormat = settings.DefaultFormat,
        _defaultQuality = settings.DefaultQuality,
        _defaultResize = settings.DefaultResize,
        _preserveAspectRatio = settings.PreserveAspectRatio,
        _allowUpscaling = settings.AllowUpscaling,
        _outputFolder = settings.OutputFolder
    };

    public ThemeMode Theme
    {
        get => _theme;
        set => SetProperty(ref _theme, value);
    }

    public ImageFormat DefaultFormat
    {
        get => _defaultFormat;
        set
        {
            if (SetProperty(ref _defaultFormat, value))
            {
                OnPropertyChanged(nameof(FormatDescription));
            }
        }
    }

    public string FormatDescription => DefaultFormat.Description();

    public int DefaultQuality
    {
        get => _defaultQuality;
        set
        {
            if (SetProperty(ref _defaultQuality, Math.Clamp(value, 1, 100)))
            {
                OnPropertyChanged(nameof(QualityLabel));
            }
        }
    }

    public string QualityLabel => DefaultQuality.ToString(CultureInfo.InvariantCulture);

    public DefaultResizeBehavior DefaultResize
    {
        get => _defaultResize;
        set => SetProperty(ref _defaultResize, value);
    }

    public bool PreserveAspectRatio
    {
        get => _preserveAspectRatio;
        set => SetProperty(ref _preserveAspectRatio, value);
    }

    public bool AllowUpscaling
    {
        get => _allowUpscaling;
        set => SetProperty(ref _allowUpscaling, value);
    }

    public string OutputFolder
    {
        get => _outputFolder;
        set => SetProperty(ref _outputFolder, value ?? string.Empty);
    }

    public AppSettings ToSettings(AppSettings source)
    {
        AppSettings updated = source.Clone();
        updated.Theme = Theme;
        updated.DefaultFormat = DefaultFormat;
        updated.DefaultQuality = DefaultQuality;
        updated.DefaultResize = DefaultResize;
        updated.PreserveAspectRatio = PreserveAspectRatio;
        updated.AllowUpscaling = AllowUpscaling;
        updated.OutputFolder = string.IsNullOrWhiteSpace(OutputFolder) ? source.OutputFolder : OutputFolder.Trim();

        switch (DefaultResize)
        {
            case DefaultResizeBehavior.Original:
                updated.ResizeEnabled = false;
                break;
            case DefaultResizeBehavior.Hd:
                updated.ResizeEnabled = true;
                updated.ResizeMode = ResizeMode.Preset;
                updated.ResizePreset = ResizePreset.Hd;
                break;
            case DefaultResizeBehavior.FullHd:
                updated.ResizeEnabled = true;
                updated.ResizeMode = ResizeMode.Preset;
                updated.ResizePreset = ResizePreset.FullHd;
                break;
            case DefaultResizeBehavior.Uhd:
                updated.ResizeEnabled = true;
                updated.ResizeMode = ResizeMode.Preset;
                updated.ResizePreset = ResizePreset.Uhd;
                break;
            case DefaultResizeBehavior.Custom:
                // Keep the resize mode currently configured on the dashboard.
                updated.DefaultResize = source.ResizeEnabled
                    ? source.DefaultResize == DefaultResizeBehavior.Original ? DefaultResizeBehavior.Custom : source.DefaultResize
                    : DefaultResizeBehavior.Custom;
                break;
        }

        return updated;
    }
}
