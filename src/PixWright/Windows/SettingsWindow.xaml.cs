using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using PixWright.Core;
using PixWright.Core.Advertising;
using PixWright.Core.Models;
using PixWright.Core.Monetization;
using PixWright.Core.Services;
using PixWright.Services;
using PixWright.ViewModels;

namespace PixWright.Windows;

public partial class SettingsWindow : Window
{
    private readonly AppServices _services;
    private readonly SettingsDraft _draft;
    private bool _initializing = true;
    private bool _busy;

    public SettingsWindow(AppServices services)
    {
        InitializeComponent();
        _services = services;
        _draft = SettingsDraft.From(services.Settings.Current);
        DataContext = _draft;

        AboutVersionText.Text = AppInfo.Version;
        VersionBadgeText.Text = $"Version {AppInfo.Version}";
        AboutPublisherText.Text = string.IsNullOrWhiteSpace(services.Config.PublisherName) ? "PixWright" : services.Config.PublisherName;
        SupportEmailButton.Content = services.Config.SupportEmail;
        CopyrightText.Text = services.Config.Store.Enabled
            ? $"© 2026 {services.Config.PublisherName}. All rights reserved. PixWright is free to download; Premium removes ads with a one-time purchase."
            : $"© 2026 {services.Config.PublisherName}. All rights reserved. PixWright is free to download and use. This edition includes no ads and no purchases.";

        bool adsEnabled = services.Config.Advertising.Enabled;
        bool storeEnabled = services.Config.Store.Enabled;
        if (!adsEnabled && !storeEnabled)
        {
            NavAdvertising.Visibility = Visibility.Collapsed;
        }
        if (!adsEnabled)
        {
            AllowAdsButton.Visibility = Visibility.Collapsed;
            DeclineAdsButton.Visibility = Visibility.Collapsed;
        }
        if (!storeEnabled)
        {
            ManagePremiumButton.Visibility = Visibility.Collapsed;
            RestorePurchaseButton.Visibility = Visibility.Collapsed;
        }

        services.Entitlement.Changed += OnExternalStateChanged;
        services.Settings.Changed += OnExternalStateChanged;

        GeneralPanel.Visibility = Visibility.Visible;

#if DEV_TEST_MODE
        DevPanel.Visibility = Visibility.Visible;
        DevSimToggle.IsChecked = services.Settings.Current.DevelopmentSimulationEnabled;
#endif
        _initializing = false;
        UpdateAdvertisingStatus();
    }

    private EntitlementService Entitlement => _services.Entitlement;

    private void OnExternalStateChanged(object? sender, EventArgs e)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(new Action(UpdateAdvertisingStatus));
            return;
        }

        UpdateAdvertisingStatus();
    }

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (GeneralPanel == null || CompressionPanel == null || AdvertisingPanel == null || AboutPanel == null)
        {
            return;
        }

        GeneralPanel.Visibility = sender == NavGeneral ? Visibility.Visible : Visibility.Collapsed;
        CompressionPanel.Visibility = sender == NavCompression ? Visibility.Visible : Visibility.Collapsed;
        AdvertisingPanel.Visibility = sender == NavAdvertising ? Visibility.Visible : Visibility.Collapsed;
        AboutPanel.Visibility = sender == NavAbout ? Visibility.Visible : Visibility.Collapsed;

        if (sender == NavAdvertising)
        {
            UpdateAdvertisingStatus();
        }
    }

    private void BrowseOutputFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Choose the output folder for converted images",
            Multiselect = false
        };

        string current = string.IsNullOrWhiteSpace(_draft.OutputFolder) ? AppPaths.DefaultOutputFolder : _draft.OutputFolder;
        if (Directory.Exists(current))
        {
            dialog.InitialDirectory = current;
        }

        if (dialog.ShowDialog(this) == true)
        {
            _draft.OutputFolder = dialog.FolderName;
        }
    }

    private void OpenOutputFolder_Click(object sender, RoutedEventArgs e)
    {
        string folder = string.IsNullOrWhiteSpace(_draft.OutputFolder) ? AppPaths.DefaultOutputFolder : _draft.OutputFolder;
        ShellHelper.OpenFolder(folder);
    }

    private void UpdateAdvertisingStatus()
    {
        if (AdStatusTitleText == null)
        {
            return;
        }

        var config = _services.Config;
        var s = _services.Settings.Current;
        bool premium = Entitlement.IsPremium;
        bool simulation = Entitlement.IsSimulation;
        bool devBuild = _services.IsDevTestBuild;

        string title;
        string detail;
        if (premium)
        {
            title = simulation ? "No ads — simulated Premium" : "No ads — Premium active";
            detail = simulation
                ? "A simulated entitlement is active in development test mode. No real Microsoft Store purchase exists."
                : "Your verified Microsoft Store entitlement removes all advertisements permanently.";
        }
        else if (!config.Advertising.Enabled)
        {
            title = "No ads in this edition";
            detail = "This edition of PixWright does not include advertising. No ad requests are sent and no banner is shown.";
        }
        else if (!config.Advertising.IsLiveConfigured)
        {
            title = "Development placeholder";
            detail = "Live AdsJumbo ads are not active in this build (no approved App ID and activation yet). Free mode shows a clearly labelled development placeholder in the banner area; no ad requests are sent.";
        }
        else if (s.AdConsent == AdConsentStatus.Granted)
        {
            title = "Live ads enabled";
            detail = "One small banner may appear at the bottom of the main window. It is hidden while images are being processed.";
        }
        else if (s.AdConsent == AdConsentStatus.Denied)
        {
            title = "Ads turned off";
            detail = "You chose not to allow ads. No ad requests are sent and the banner slot stays hidden. All image tools remain fully available.";
        }
        else
        {
            title = "Advertising consent needed";
            detail = "No advertisement is loaded until you choose to allow ads.";
        }

        if (devBuild && simulation)
        {
            detail += " Development test mode is active: purchases are simulated locally.";
        }

        AdStatusTitleText.Text = title;
        AdStatusDetailText.Text = detail;

        // Consent badge and meta
        switch (s.AdConsent)
        {
            case AdConsentStatus.Granted:
                ConsentStatusText.Text = "Allowed";
                ConsentBadge.SetResourceReference(Border.BackgroundProperty, "SuccessSoftBrush");
                ConsentStatusText.SetResourceReference(TextBlock.ForegroundProperty, "SuccessBrush");
                break;
            case AdConsentStatus.Denied:
                ConsentStatusText.Text = "Turned off";
                ConsentBadge.SetResourceReference(Border.BackgroundProperty, "CardAltBrush");
                ConsentStatusText.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
                break;
            default:
                ConsentStatusText.Text = "Not set";
                ConsentBadge.SetResourceReference(Border.BackgroundProperty, "WarningSoftBrush");
                ConsentStatusText.SetResourceReference(TextBlock.ForegroundProperty, "WarningBrush");
                break;
        }

        if (DateTimeOffset.TryParse(s.AdConsentTimestampUtc, out DateTimeOffset timestamp))
        {
            string region = string.IsNullOrWhiteSpace(s.AdConsentRegion) ? "unknown region" : s.AdConsentRegion;
            ConsentMetaText.Text = $"Last updated {timestamp.ToLocalTime():yyyy-MM-dd HH:mm} · region {region}";
        }
        else
        {
            ConsentMetaText.Text = "No choice recorded yet.";
        }

        // Premium badge
        string price = string.IsNullOrWhiteSpace(config.Store.DisplayPrice) ? "€1.99" : config.Store.DisplayPrice;
        if (!config.Store.Enabled)
        {
            PremiumStatusTitleText.Text = "All features included";
            PremiumBadge.SetResourceReference(Border.BackgroundProperty, "SuccessSoftBrush");
            PremiumStatusTitleText.SetResourceReference(TextBlock.ForegroundProperty, "SuccessBrush");
            PremiumStatusDetailText.Text = "This edition of PixWright includes every image tool with no ads and no purchases.";
        }
        else if (premium)
        {
            PremiumStatusTitleText.Text = simulation ? "Premium (simulated)" : "Premium active";
            PremiumBadge.SetResourceReference(Border.BackgroundProperty, "SuccessSoftBrush");
            PremiumStatusTitleText.SetResourceReference(TextBlock.ForegroundProperty, "SuccessBrush");
            PremiumStatusDetailText.Text = simulation
                ? "Simulated entitlement active in development test mode. Use “Manage Premium…” to test resetting it."
                : "Ads are permanently removed. Your purchase is tied to your Microsoft account and can be restored on any device.";
        }
        else
        {
            PremiumStatusTitleText.Text = "Free version";
            PremiumBadge.SetResourceReference(Border.BackgroundProperty, "AccentSoftBrush");
            PremiumStatusTitleText.SetResourceReference(TextBlock.ForegroundProperty, "AccentTextBrush");
            PremiumStatusDetailText.Text = $"PixWright Premium – Remove Ads Forever costs {price} as a one-time purchase. No subscription and no recurring charges. All image tools are already included in the Free version.";
        }

#if DEV_TEST_MODE
        if (DevSimToggle != null)
        {
            bool desired = s.DevelopmentSimulationEnabled;
            if (DevSimToggle.IsChecked != desired && !_initializing)
            {
                _initializing = true;
                DevSimToggle.IsChecked = desired;
                _initializing = false;
            }
        }
#endif
    }

    private void ApplyConsent(AdConsentStatus status)
    {
        string region = PrivacyRegions.DetectRegionCode();
        _services.Settings.Update(s =>
        {
            s.AdConsent = status;
            s.AdConsentTimestampUtc = DateTimeOffset.UtcNow.ToString("O");
            s.AdConsentRegion = region;
        });
        UpdateAdvertisingStatus();
    }

    private void AllowAds_Click(object sender, RoutedEventArgs e) => ApplyConsent(AdConsentStatus.Granted);

    private void DeclineAds_Click(object sender, RoutedEventArgs e) => ApplyConsent(AdConsentStatus.Denied);

    private void AdsPrivacy_Click(object sender, RoutedEventArgs e) => ShellHelper.OpenUrl(_services.Config.AdsJumboPrivacyUrl);

    private void PrivacyPolicy_Click(object sender, RoutedEventArgs e) => ShellHelper.OpenLocalFile(AppPaths.PrivacyPolicyFile);

    private void ManagePremium_Click(object sender, RoutedEventArgs e)
    {
        var window = new PremiumWindow(_services) { Owner = this };
        window.ShowDialog();
        UpdateAdvertisingStatus();
    }

    private async void RestorePurchase_Click(object sender, RoutedEventArgs e)
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        ManagePremiumButton.IsEnabled = false;
        RestorePurchaseButton.IsEnabled = false;
        PremiumResultText.Visibility = Visibility.Visible;
        PremiumResultText.Text = Entitlement.IsSimulation ? "Checking simulated entitlement…" : "Checking your Microsoft Store purchases…";
        PremiumResultText.SetResourceReference(TextBlock.ForegroundProperty, "AccentTextBrush");

        try
        {
            StoreEntitlementResult result = await Entitlement.RefreshEntitlementAsync();
            switch (result.Status)
            {
                case StoreEntitlementStatus.Owned:
                    PremiumResultText.Text = Entitlement.IsSimulation
                        ? "Simulated entitlement restored. Premium is active in development test mode."
                        : "Purchase restored. PixWright Premium is active — all ads are removed forever.";
                    PremiumResultText.SetResourceReference(TextBlock.ForegroundProperty, "SuccessBrush");
                    break;
                case StoreEntitlementStatus.NotOwned:
                    PremiumResultText.Text = Entitlement.IsSimulation
                        ? "No simulated entitlement was found. Open Manage Premium… to simulate a purchase."
                        : "No previous PixWright Premium purchase was found for this Microsoft account.";
                    PremiumResultText.SetResourceReference(TextBlock.ForegroundProperty, "WarningBrush");
                    break;
                default:
                    PremiumResultText.Text = result.Message;
                    PremiumResultText.SetResourceReference(TextBlock.ForegroundProperty, "WarningBrush");
                    break;
            }
        }
        catch (Exception ex)
        {
            LogService.Error("Restore purchase failed from Settings", ex);
            PremiumResultText.Text = "Microsoft Store services aren't available right now. PixWright still works fully for free.";
            PremiumResultText.SetResourceReference(TextBlock.ForegroundProperty, "DangerBrush");
        }
        finally
        {
            _busy = false;
            ManagePremiumButton.IsEnabled = true;
            RestorePurchaseButton.IsEnabled = true;
            UpdateAdvertisingStatus();
        }
    }

    private async void DevSimToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing || DevSimToggle == null)
        {
            return;
        }

        bool enabled = DevSimToggle.IsChecked == true;
        PremiumResultText.Visibility = Visibility.Visible;
        PremiumResultText.Text = enabled
            ? "Switching to development test mode. Purchases will be simulated."
            : "Switching back to the real Microsoft Store provider.";
        PremiumResultText.SetResourceReference(TextBlock.ForegroundProperty, "AccentTextBrush");

        try
        {
            await _services.SetDevSimulationAsync(enabled);
            PremiumResultText.Text = enabled
                ? "Development test mode enabled. Purchases are simulated locally; no real Store transaction can occur."
                : "Switched back to the real Microsoft Store provider.";
            PremiumResultText.SetResourceReference(TextBlock.ForegroundProperty, enabled ? "WarningBrush" : "AccentTextBrush");
            if (enabled)
            {
                await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.ContextIdle);
            }
        }
        finally
        {
            UpdateAdvertisingStatus();
        }
    }

    private void SupportEmail_Click(object sender, RoutedEventArgs e)
    {
        string email = _services.Config.SupportEmail;
        if (!string.IsNullOrWhiteSpace(email))
        {
            ShellHelper.OpenUrl("mailto:" + email);
        }
    }

    private void ThirdPartyLicenses_Click(object sender, RoutedEventArgs e)
    {
        string path = AppPaths.ThirdPartyNoticesFile;
        string text;
        try
        {
            text = File.Exists(path) ? File.ReadAllText(path) : "Third-party license notices are not available in this build.";
        }
        catch (Exception ex)
        {
            text = "The license file could not be read: " + ex.Message;
        }

        AppDialog.Show(this, "Third-party license notices", text, "Close", secondaryText: null, iconGlyph: "\uE8A5");
    }

    private void CheckForUpdates_Click(object sender, RoutedEventArgs e)
    {
        string message = _services.Config.Store.Enabled
            ? $"PixWright {AppInfo.Version}\n\n" +
              "This build does not contact an update server. When PixWright is distributed through the Microsoft Store, new versions are delivered and installed automatically by the Store.\n\n" +
              "For a portable copy, download the latest release from the official PixWright page and replace the application files (your settings and converted images stay untouched)."
            : $"PixWright {AppInfo.Version}\n\n" +
              "This build does not contact an update server. Check the page where you downloaded PixWright for a newer release, then replace the application files (your settings and converted images stay untouched).";
        AppDialog.Show(this, "Check for updates", message, "OK", iconGlyph: "\uE72C");
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        string folder = _draft.OutputFolder;
        if (string.IsNullOrWhiteSpace(folder))
        {
            folder = AppPaths.DefaultOutputFolder;
        }
        else
        {
            folder = folder.Trim();
        }

        try
        {
            string? directory = Path.GetDirectoryName(folder);
            if (string.IsNullOrWhiteSpace(directory))
            {
                AppDialog.Show(this, "Invalid output folder", "Enter a full folder path, for example C:\\Users\\YourName\\Pictures\\PixWright Output.", "OK", danger: true);
                return;
            }
        }
        catch (Exception)
        {
            AppDialog.Show(this, "Invalid output folder", "That output folder path is not valid. Choose another folder.", "OK", danger: true);
            return;
        }

        _draft.OutputFolder = folder;
        AppSettings updated = _draft.ToSettings(_services.Settings.Current);
        _services.Settings.Replace(updated);
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
