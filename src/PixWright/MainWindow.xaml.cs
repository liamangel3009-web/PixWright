using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using PixWright.Core;
using PixWright.Core.Advertising;
using PixWright.Core.Imaging;
using PixWright.Core.Models;
using PixWright.Core.Monetization;
using PixWright.Core.Services;
using PixWright.Services;
using PixWright.ViewModels;
using PixWright.Windows;

namespace PixWright;

public partial class MainWindow : Window
{
    private readonly AppServices _services;
    private readonly MainViewModel _vm;
    private readonly AdvertisingService _ads;
    private List<string> _startupImports;
    private QueueItemViewModel? _previewItem;
    private bool _loaded;
    private bool _syncingSelectAll;
    private bool _closeAfterCancel;
    private ThemeMode _lastAppliedTheme;
    private DateTime _lastActivationEntitlementCheck = DateTime.MinValue;

    public MainWindow(AppServices services, IReadOnlyList<string> startupImports)
    {
        InitializeComponent();

        _services = services;
        _startupImports = startupImports.ToList();
        _lastAppliedTheme = services.Settings.Current.Theme;

        _vm = new MainViewModel(services);
        DataContext = _vm;

        _ads = new AdvertisingService(services.Config, services.Settings, services.Entitlement);
        _ads.Attach(AdWebView, this);
        _ads.StateChanged += (_, _) => UpdateBannerUi();

        _vm.QueueChanged += (_, _) => UpdateQueueUi();
        _vm.ProcessingStateChanged += (_, _) =>
        {
            _ads.SetProcessing(_vm.IsProcessing);
            UpdateQueueUi();
        };
        _vm.ProcessingCompleted += OnProcessingCompleted;

        _services.Entitlement.Changed += OnEntitlementChanged;
        _services.Settings.Changed += OnSettingsChangedExternal;
    }

    // ---------------------------------------------------------------- lifecycle

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (_loaded)
        {
            return;
        }

        _loaded = true;

        try
        {
            Rect area = SystemParameters.WorkArea;
            Width = Math.Min(Width, Math.Max(MinWidth, area.Width - 20));
            Height = Math.Min(Height, Math.Max(MinHeight, area.Height - 10));
        }
        catch (Exception)
        {
            // Keep the designed size if WorkArea is unavailable.
        }

        UpdatePremiumUi();
        UpdateQueueUi();

        if (_services.Config.Store.Enabled)
        {
            try
            {
                await _services.Entitlement.RefreshEntitlementAsync();
            }
            catch (Exception ex)
            {
                LogService.Error("Startup entitlement check failed", ex);
            }
        }

        UpdatePremiumUi();

        if (_services.Config.Advertising.Enabled
            && _services.Settings.Current.AdConsent == AdConsentStatus.Unknown
            && !_services.Entitlement.IsPremium)
        {
            await Task.Delay(220);
            await ShowConsentDialogAsync();
        }

        _ads.Start();
        UpdateBannerUi();

        if (_startupImports.Count > 0)
        {
            var imports = _startupImports.ToList();
            _startupImports = [];
            await ImportPathsAsync(imports);
        }

        UpdateQueueUi();
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (_vm.IsProcessing)
        {
            e.Cancel = true;
            if (!_closeAfterCancel)
            {
                bool confirmed = AppDialog.Show(
                    this,
                    "Cancel conversion and exit?",
                    "Images are still being converted. Cancel the remaining images and exit PixWright?\n\nCompleted output files are kept, and original files are never modified.",
                    "Cancel & exit",
                    "Keep working",
                    danger: true,
                    iconGlyph: "\uE7BA");
                if (confirmed)
                {
                    _closeAfterCancel = true;
                    _vm.CancelProcessing();
                }
            }

            return;
        }

        try
        {
            _vm.FlushSettings();
        }
        catch (Exception ex)
        {
            LogService.Error("Could not flush settings on exit", ex);
        }

        _services.Entitlement.Changed -= OnEntitlementChanged;
        _services.Settings.Changed -= OnSettingsChangedExternal;
        _ads.Dispose();
    }

    private void Window_Activated(object? sender, EventArgs e)
    {
        if (!_loaded)
        {
            return;
        }

        _ads.OnWindowActivated();

        // Returning from the Microsoft Store re-checks the real durable entitlement.
        if (!_services.Entitlement.IsPremium
            && !_services.Entitlement.IsSimulation
            && _services.Config.Store.IsConfigured
            && DateTime.UtcNow - _lastActivationEntitlementCheck > TimeSpan.FromSeconds(15))
        {
            _lastActivationEntitlementCheck = DateTime.UtcNow;
            _ = RefreshEntitlementAfterActivationAsync();
        }
    }

    private async Task RefreshEntitlementAfterActivationAsync()
    {
        try
        {
            await _services.Entitlement.RefreshEntitlementAsync();
        }
        catch (Exception ex)
        {
            LogService.Warn("Entitlement refresh on activation failed: " + ex.Message);
        }
    }

    // ---------------------------------------------------------------- external state

    private void OnEntitlementChanged(object? sender, EventArgs e)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(new Action(() => OnEntitlementChanged(sender, e)));
            return;
        }

        UpdatePremiumUi();
        UpdateBannerUi();
    }

    private void OnSettingsChangedExternal(object? sender, EventArgs e)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(new Action(() => OnSettingsChangedExternal(sender, e)));
            return;
        }

        ThemeMode theme = _services.Settings.Current.Theme;
        if (theme != _lastAppliedTheme)
        {
            _lastAppliedTheme = theme;
            App.Instance?.ApplyTheme(theme);
        }

        UpdatePremiumUi();
        UpdateBannerUi();
    }

    private void UpdatePremiumUi()
    {
        if (PremiumButton == null)
        {
            return;
        }

        bool storeEnabled = _services.Config.Store.Enabled;
        PremiumButton.Visibility = storeEnabled ? Visibility.Visible : Visibility.Collapsed;
        if (!storeEnabled)
        {
            DevBadge.Visibility = Visibility.Collapsed;
            return;
        }

        EntitlementService entitlement = _services.Entitlement;
        bool premium = entitlement.IsPremium;
        bool simulation = entitlement.IsSimulation && _services.IsDevTestBuild;

        DevBadge.Visibility = simulation ? Visibility.Visible : Visibility.Collapsed;

        if (premium)
        {
            PremiumButton.SetResourceReference(FrameworkElement.StyleProperty, "SuccessSoftButton");
            PremiumButtonText.Text = simulation ? "Premium active · SIM" : "Premium active";
            PremiumButtonIcon.SetResourceReference(TextBlock.ForegroundProperty, "SuccessBrush");
        }
        else
        {
            string price = string.IsNullOrWhiteSpace(_services.Config.Store.DisplayPrice) ? "€1.99" : _services.Config.Store.DisplayPrice;
            PremiumButton.SetResourceReference(FrameworkElement.StyleProperty, "PrimaryButton");
            PremiumButtonText.Text = $"Remove ads · {price}";
            PremiumButtonIcon.SetResourceReference(TextBlock.ForegroundProperty, "WhiteBrush");
        }

        System.Windows.Automation.AutomationProperties.SetName(PremiumButton, PremiumButtonText.Text);
    }

    private void UpdateBannerUi()
    {
        if (BannerHost == null || _ads == null)
        {
            return;
        }

        AdSlotState state = _ads.State;
        bool visible = AdPolicy.IsSlotVisible(state);

        BannerHost.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        AdWebView.Visibility = state == AdSlotState.Loaded ? Visibility.Visible : Visibility.Collapsed;
        BannerPlaceholder.Visibility = state == AdSlotState.DevelopmentPlaceholder ? Visibility.Visible : Visibility.Collapsed;
        BannerConsent.Visibility = state == AdSlotState.NeedsConsent ? Visibility.Visible : Visibility.Collapsed;
        BannerLoading.Visibility = state == AdSlotState.ReadyToLoad ? Visibility.Visible : Visibility.Collapsed;

        if (state == AdSlotState.DevelopmentPlaceholder)
        {
            BannerPlaceholderSubtext.Text = _ads.IsSimulationActive
                ? "Development test mode — live ads are not active. No ad requests are sent."
                : "Live AdsJumbo ads are not active yet (App ID and activation required). No ad requests are sent.";
        }
    }

    // ---------------------------------------------------------------- consent

    private async Task ShowConsentDialogAsync()
    {
        string region = PrivacyRegions.DetectRegionCode();
        var dialog = new ConsentWindow(_services.Config, region) { Owner = this };
        dialog.ShowDialog();
        AdConsentStatus choice = dialog.Result;

        _services.Settings.Update(s =>
        {
            s.AdConsent = choice;
            s.AdConsentTimestampUtc = DateTimeOffset.UtcNow.ToString("O");
            s.AdConsentRegion = region;
        });

        _ads.NotifyConsentChanged();
        UpdateBannerUi();
        await Task.CompletedTask;
    }

    private async void BannerConsent_Click(object sender, RoutedEventArgs e)
    {
        await ShowConsentDialogAsync();
    }

    // ---------------------------------------------------------------- queue UI

    private void UpdateQueueUi()
    {
        if (!_loaded)
        {
            return;
        }

        bool processing = _vm.IsProcessing;
        int total = _vm.Items.Count;
        int selected = QueueList.SelectedItems.Count;

        AddImagesButton.IsEnabled = !processing;
        AddFolderButton.IsEnabled = !processing;
        HeaderSelectAllCheck.IsEnabled = !processing && total > 0;
        _syncingSelectAll = true;
        HeaderSelectAllCheck.IsChecked = total > 0 && selected == total;
        _syncingSelectAll = false;
        RemoveSelectedButton.IsEnabled = !processing && selected > 0;
        ClearQueueButton.IsEnabled = !processing && total > 0;

        UpdatePreviewPanel();
    }

    private void UpdatePreviewPanel()
    {
        var selected = QueueList.SelectedItem as QueueItemViewModel;
        if (selected != null && selected.IsCompleted)
        {
            PreviewPanel.DataContext = selected;
            PreviewPanel.Visibility = Visibility.Visible;
            if (!ReferenceEquals(_previewItem, selected) || selected.NeedsBeforePreview || selected.NeedsAfterPreview)
            {
                _previewItem = selected;
                _ = _vm.EnsurePreviewsAsync(selected);
            }
        }
        else
        {
            PreviewPanel.Visibility = Visibility.Collapsed;
            PreviewPanel.DataContext = null;
            _previewItem = null;
        }
    }

    private void QueueList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateQueueUi();
    }

    private void SelectAll_Checked(object sender, RoutedEventArgs e)
    {
        if (_syncingSelectAll || !_loaded || QueueList == null)
        {
            return;
        }

        if (_vm.Items.Count > 0 && !_vm.IsProcessing)
        {
            QueueList.SelectAll();
        }

        UpdateQueueUi();
    }

    private void SelectAll_Unchecked(object sender, RoutedEventArgs e)
    {
        if (_syncingSelectAll || !_loaded || QueueList == null)
        {
            return;
        }

        if (QueueList.SelectedItems.Count > 0)
        {
            QueueList.UnselectAll();
        }

        UpdateQueueUi();
    }

    private void RemoveSelected_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.IsProcessing)
        {
            return;
        }

        var selected = QueueList.SelectedItems.Cast<QueueItemViewModel>().ToList();
        if (selected.Count == 0)
        {
            return;
        }

        int removed = _vm.RemoveItems(selected);
        if (removed > 0)
        {
            QueueList.UnselectAll();
        }

        UpdateQueueUi();
    }

    private void RemoveItem_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.IsProcessing)
        {
            return;
        }

        if (sender is FrameworkElement { DataContext: QueueItemViewModel item })
        {
            _vm.RemoveItems([item]);
            UpdateQueueUi();
        }
    }

    private void ClearQueue_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.IsProcessing || _vm.Items.Count == 0)
        {
            return;
        }

        bool confirmed = AppDialog.Show(
            this,
            "Clear the queue?",
            $"Remove all {_vm.Items.Count} image{(_vm.Items.Count == 1 ? "" : "s")} from the queue?\n\nOriginal files are never deleted. Output files that were already converted stay in the output folder.",
            "Clear queue",
            "Cancel",
            danger: true,
            iconGlyph: "\uE74D");

        if (confirmed)
        {
            _vm.ClearQueue();
            UpdateQueueUi();
        }
    }

    private async void Window_Drop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        HighlightDropZone(false);

        if (_vm.IsProcessing)
        {
            return;
        }

        if (e.Data.GetData(DataFormats.FileDrop) is string[] paths && paths.Length > 0)
        {
            await ImportPathsAsync(paths);
        }
    }

    private void Window_DragEnter(object sender, DragEventArgs e) => HandleDragOver(e);

    private void Window_DragOver(object sender, DragEventArgs e) => HandleDragOver(e);

    private void Window_DragLeave(object sender, DragEventArgs e) => HighlightDropZone(false);

    private void HandleDragOver(DragEventArgs e)
    {
        if (!_vm.IsProcessing && e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            HighlightDropZone(true);
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }

        e.Handled = true;
    }

    private void HighlightDropZone(bool active)
    {
        if (DropZoneBorder == null)
        {
            return;
        }

        if (active)
        {
            DropZoneBorder.SetResourceReference(Border.BackgroundProperty, "AccentSoftBrush");
            DropZoneBorder.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
        }
        else
        {
            DropZoneBorder.SetResourceReference(Border.BackgroundProperty, "DropZoneBrush");
            DropZoneBorder.SetResourceReference(Border.BorderBrushProperty, "BorderStrongBrush");
        }
    }

    private async Task ImportPathsAsync(IEnumerable<string> paths)
    {
        if (_vm.IsProcessing)
        {
            return;
        }

        try
        {
            await _vm.AddPathsAsync(paths);
        }
        catch (Exception ex)
        {
            LogService.Error("Import failed", ex);
            AppDialog.Show(this, "Could not add images", "PixWright could not read the selected files.\n\n" + ex.Message, "OK", danger: true);
        }

        UpdateQueueUi();
    }

    // ---------------------------------------------------------------- add / browse

    private async void AddImages_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.IsProcessing)
        {
            return;
        }

        var dialog = new OpenFileDialog
        {
            Title = "Add images",
            Multiselect = true,
            CheckFileExists = true,
            Filter = "Images (JPG, PNG, WebP, BMP)|*.jpg;*.jpeg;*.png;*.webp;*.bmp|JPEG images (*.jpg;*.jpeg)|*.jpg;*.jpeg|PNG images (*.png)|*.png|WebP images (*.webp)|*.webp|BMP images (*.bmp)|*.bmp|All files (*.*)|*.*"
        };

        if (dialog.ShowDialog(this) == true)
        {
            await ImportPathsAsync(dialog.FileNames);
        }
    }

    private async void AddFolder_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.IsProcessing)
        {
            return;
        }

        var dialog = new OpenFolderDialog
        {
            Title = "Add images from a folder (top level only)",
            Multiselect = false
        };

        if (dialog.ShowDialog(this) == true)
        {
            await ImportPathsAsync([dialog.FolderName]);
        }
    }

    // ---------------------------------------------------------------- settings panel actions

    private void QualityPreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string tag } && int.TryParse(tag, out int quality))
        {
            _vm.Quality = quality;
        }
    }

    private void ResetSettings_Click(object sender, RoutedEventArgs e)
    {
        _vm.OutputFormat = ImageFormat.Jpg;
        _vm.Quality = 80;
        _vm.ResizeEnabled = false;
        _vm.ResizeMode = PixWright.Core.Models.ResizeMode.Preset;
        _vm.SelectedPreset = ResizePreset.FullHd;
        _vm.WidthText = string.Empty;
        _vm.HeightText = string.Empty;
        _vm.PercentText = "100";
        _vm.PreserveAspectRatio = true;
        _vm.AllowUpscaling = false;
        _vm.BackgroundHex = "#FFFFFF";
        _vm.OutputFolder = AppPaths.DefaultOutputFolder;
        UpdateQueueUi();
    }

    private void ChangeOutputFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Choose the output folder",
            Multiselect = false
        };

        if (Directory.Exists(_vm.OutputFolder))
        {
            dialog.InitialDirectory = _vm.OutputFolder;
        }

        if (dialog.ShowDialog(this) == true)
        {
            _vm.OutputFolder = dialog.FolderName;
        }
    }

    private void OpenOutputFolder_Click(object sender, RoutedEventArgs e)
    {
        ShellHelper.OpenFolder(_vm.OutputFolder);
    }

    private void BackgroundColor_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ColorPickerWindow(_vm.BackgroundHex) { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            _vm.BackgroundHex = dialog.SelectedHex;
        }
    }

    // ---------------------------------------------------------------- conversion

    private async void Convert_Click(object sender, RoutedEventArgs e)
    {
        if (!_vm.CanConvert)
        {
            return;
        }

        if (!_vm.TryGetOptions(out _, out string? error))
        {
            AppDialog.Show(this, "Check your resize settings", error ?? "Some settings need attention before converting.", "OK", danger: true);
            return;
        }

        await _vm.ConvertAsync();
        UpdateQueueUi();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        _vm.CancelProcessing();
        UpdateQueueUi();
    }

    private void OnProcessingCompleted(object? sender, BatchSummary? summary)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(new Action(() => OnProcessingCompleted(sender, summary)));
            return;
        }

        if (_closeAfterCancel)
        {
            _closeAfterCancel = false;
            Close();
            return;
        }

        UpdateQueueUi();

        if (summary != null && summary.CompletedCount > 0)
        {
            var current = QueueList.SelectedItem as QueueItemViewModel;
            if (current == null || !current.IsCompleted)
            {
                var first = _vm.Items.FirstOrDefault(i => i.IsCompleted);
                if (first != null)
                {
                    QueueList.SelectedItem = first;
                    QueueList.ScrollIntoView(first);
                }
            }
        }

        UpdatePreviewPanel();

        if (summary == null && !string.IsNullOrWhiteSpace(_vm.StatusMessage))
        {
            AppDialog.Show(this, "Conversion could not complete", _vm.StatusMessage, "OK", danger: true);
        }
    }

    private void OpenResultFile_Click(object sender, RoutedEventArgs e)
    {
        string? path = _previewItem?.Result?.OutputPath;
        ShellHelper.OpenLocalFile(path ?? string.Empty);
    }

    private void RevealResultFile_Click(object sender, RoutedEventArgs e)
    {
        string? path = _previewItem?.Result?.OutputPath;
        ShellHelper.RevealFile(path);
    }

    // ---------------------------------------------------------------- header actions

    private void PremiumButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_services.Config.Store.Enabled)
        {
            return;
        }

        var dialog = new PremiumWindow(_services) { Owner = this };
        dialog.ShowDialog();
        UpdatePremiumUi();
        UpdateBannerUi();
        UpdateQueueUi();
    }

    private void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SettingsWindow(_services) { Owner = this };
        bool? saved = dialog.ShowDialog();
        if (saved == true)
        {
            _vm.ApplySettings(_services.Settings.Current);
            ThemeMode theme = _services.Settings.Current.Theme;
            if (theme != _lastAppliedTheme)
            {
                _lastAppliedTheme = theme;
                App.Instance?.ApplyTheme(theme);
            }
        }

        UpdatePremiumUi();
        UpdateBannerUi();
        UpdateQueueUi();
    }
}
