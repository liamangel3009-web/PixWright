using System.ComponentModel;
using System.Globalization;
using System.Windows;
using PixWright.Core;
using PixWright.Core.Advertising;
using PixWright.Core.Models;
using PixWright.Core.Services;
using PixWright.Services;

namespace PixWright.Windows;

public partial class ConsentWindow : Window
{
    private readonly AppConfig _config;

    public AdConsentStatus Result { get; private set; } = AdConsentStatus.Denied;

    public ConsentWindow(AppConfig config, string regionCode)
    {
        InitializeComponent();
        _config = config;

        bool enhanced = PrivacyRegions.HasEnhancedConsentNotice(regionCode);
        string regionName = DescribeRegion(regionCode);
        RegionNoticeText.Text = enhanced
            ? $"Your region ({regionName}) requires explicit consent before advertising cookies or identifiers are used. No ad — personalized or otherwise — is loaded unless you choose Allow ads."
            : "PixWright asks for your permission before loading any ad, wherever you are. No ad is loaded unless you choose Allow ads.";
    }

    private static string DescribeRegion(string regionCode)
    {
        if (string.IsNullOrWhiteSpace(regionCode))
        {
            return "EU / EEA";
        }

        try
        {
            var region = new RegionInfo(regionCode);
            return $"{region.EnglishName}, {regionCode}";
        }
        catch (Exception)
        {
            return regionCode;
        }
    }

    private void AllowButton_Click(object sender, RoutedEventArgs e)
    {
        Result = AdConsentStatus.Granted;
        DialogResult = true;
        Close();
    }

    private void DeclineButton_Click(object sender, RoutedEventArgs e)
    {
        Result = AdConsentStatus.Denied;
        DialogResult = false;
        Close();
    }

    private void AdsJumboPrivacyLink_Click(object sender, RoutedEventArgs e) =>
        ShellHelper.OpenUrl(_config.AdsJumboPrivacyUrl);

    private void PixWrightPrivacyLink_Click(object sender, RoutedEventArgs e) =>
        ShellHelper.OpenLocalFile(AppPaths.PrivacyPolicyFile);

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        // Closing the window without a choice counts as declining; nothing is loaded.
        if (DialogResult == null)
        {
            Result = AdConsentStatus.Denied;
        }
    }
}
