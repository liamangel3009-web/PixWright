using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PixWright.Core;
using PixWright.Core.Monetization;
using PixWright.Core.Services;
using PixWright.Services;

namespace PixWright.Windows;

public partial class PremiumWindow : Window
{
    private readonly AppServices _services;
    private bool _busy;

    public PremiumWindow(AppServices services)
    {
        InitializeComponent();
        _services = services;
        _services.Entitlement.Changed += OnEntitlementChanged;

        string price = string.IsNullOrWhiteSpace(_services.Config.Store.DisplayPrice) ? "€1.99" : _services.Config.Store.DisplayPrice;
        HeroPriceText.Text = price;
        PurchaseButton.Content = $"Remove ads — {price}";

        UpdateState();
    }

    private EntitlementService Entitlement => _services.Entitlement;

    private void OnEntitlementChanged(object? sender, EventArgs e)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(new Action(UpdateState));
            return;
        }

        UpdateState();
    }

    private void UpdateState()
    {
        bool premium = Entitlement.IsPremium;
        bool simulation = Entitlement.IsSimulation;

        if (premium)
        {
            StatusTitleText.Text = simulation ? "Premium active (simulated)" : "Premium active";
            StatusDetailText.Text = simulation
                ? "Simulated entitlement — development test mode. No real purchase was made."
                : "Thank you for supporting PixWright. All ads are permanently removed on this account.";
            StateIconBadge.SetResourceReference(Border.BackgroundProperty, "SuccessSoftBrush");
            StateIconText.SetResourceReference(TextBlock.ForegroundProperty, "SuccessBrush");
            StateIconText.Text = "\uE73E";
            StateCard.SetResourceReference(Border.BackgroundProperty, "SuccessSoftBrush");
            StateCard.SetResourceReference(Border.BorderBrushProperty, "SuccessBrush");

            PurchaseButton.Visibility = Visibility.Collapsed;
            RestoreButton.Visibility = Visibility.Collapsed;
            CloseButton.Content = "Done";
            CloseButton.SetResourceReference(FrameworkElement.StyleProperty, "PrimaryButton");
            CloseButton.Margin = new Thickness(0);
            System.Windows.Controls.Grid.SetColumn(CloseButton, 0);
            System.Windows.Controls.Grid.SetColumnSpan(CloseButton, 2);
            StateCard.Opacity = 1;
        }
        else
        {
            StatusTitleText.Text = simulation ? "Free version (simulation active)" : "Free version";
            StatusDetailText.Text = simulation
                ? "Development test mode is on. Use the simulation controls below; no real Store transaction can occur."
                : "A single small banner is shown at the bottom of the main window. All image tools are already included.";
            StateIconBadge.SetResourceReference(Border.BackgroundProperty, "AccentSoftBrush");
            StateIconText.SetResourceReference(TextBlock.ForegroundProperty, "AccentTextBrush");
            StateIconText.Text = "\uE735";
            StateCard.SetResourceReference(Border.BackgroundProperty, "CardAltBrush");
            StateCard.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");

            PurchaseButton.Visibility = Visibility.Visible;
            RestoreButton.Visibility = Visibility.Visible;
            CloseButton.Content = "Not now";
            CloseButton.SetResourceReference(FrameworkElement.StyleProperty, "GhostButton");
            CloseButton.Margin = new Thickness(5, 0, 0, 0);
            System.Windows.Controls.Grid.SetColumn(CloseButton, 1);
            System.Windows.Controls.Grid.SetColumnSpan(CloseButton, 1);
        }

        bool canInteract = !_busy;
        PurchaseButton.IsEnabled = canInteract;
        RestoreButton.IsEnabled = canInteract;
        CloseButton.IsEnabled = true;

        bool showSim = _services.IsDevTestBuild && simulation;
        SimPanel.Visibility = showSim ? Visibility.Visible : Visibility.Collapsed;
        SimPanel.IsEnabled = canInteract;
        BenefitsSection.Visibility = showSim ? Visibility.Collapsed : Visibility.Visible;

        string price = string.IsNullOrWhiteSpace(_services.Config.Store.DisplayPrice) ? "€1.99" : _services.Config.Store.DisplayPrice;
        PurchaseButton.Content = simulation ? $"Simulate purchase — {price}" : $"Remove ads — {price}";
    }

    private void SetMessage(string text, string brushKey)
    {
        MessageCard.Visibility = string.IsNullOrWhiteSpace(text) ? Visibility.Collapsed : Visibility.Visible;
        MessageText.Text = text;
        MessageText.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
        MessageCard.SetResourceReference(Border.BackgroundProperty, brushKey switch
        {
            "SuccessBrush" => "SuccessSoftBrush",
            "DangerBrush" => "DangerSoftBrush",
            "WarningBrush" => "WarningSoftBrush",
            _ => "AccentSoftBrush"
        });
        MessageCard.SetResourceReference(Border.BorderBrushProperty, brushKey switch
        {
            "SuccessBrush" => "SuccessBrush",
            "DangerBrush" => "DangerBrush",
            "WarningBrush" => "WarningBorderBrush",
            _ => "AccentSoftBorderBrush"
        });
    }

    private async Task RunPurchaseAsync(string? pendingMessage = null)
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        UpdateState();
        SetMessage(pendingMessage ?? (Entitlement.IsSimulation ? "Running simulated purchase…" : "Contacting the Microsoft Store…"), "AccentTextBrush");

        try
        {
            PurchaseFlowResult result = await Entitlement.PurchaseAsync();
            string brushKey = result.Success ? "SuccessBrush"
                : result.Status is PurchaseAttemptStatus.Cancelled or PurchaseAttemptStatus.NotPurchased ? "WarningBrush"
                : "DangerBrush";
            SetMessage(result.Message, brushKey);
        }
        catch (Exception ex)
        {
            LogService.Error("Unexpected purchase flow error", ex);
            SetMessage("The purchase could not be completed. PixWright still works fully for free.", "DangerBrush");
        }
        finally
        {
            _busy = false;
            UpdateState();
        }
    }

    private async void PurchaseButton_Click(object sender, RoutedEventArgs e)
    {
        await RunPurchaseAsync();
    }

    private async void RestoreButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        UpdateState();
        SetMessage(Entitlement.IsSimulation ? "Checking simulated entitlement…" : "Checking your Microsoft Store purchases…", "AccentTextBrush");

        try
        {
            StoreEntitlementResult result = await Entitlement.RefreshEntitlementAsync();
            switch (result.Status)
            {
                case StoreEntitlementStatus.Owned:
                    SetMessage(Entitlement.IsSimulation
                        ? "Simulated entitlement restored. Premium is active in development test mode."
                        : "Purchase restored. PixWright Premium is active — all ads are removed forever.", "SuccessBrush");
                    break;
                case StoreEntitlementStatus.NotOwned:
                    SetMessage(Entitlement.IsSimulation
                        ? "No simulated entitlement was found. Use “Simulate successful purchase” to create one."
                        : "No previous PixWright Premium purchase was found for this Microsoft account.", "WarningBrush");
                    break;
                default:
                    SetMessage(result.Message, "WarningBrush");
                    break;
            }
        }
        catch (Exception ex)
        {
            LogService.Error("Restore purchase failed", ex);
            SetMessage("Microsoft Store services aren't available right now. PixWright still works fully for free.", "DangerBrush");
        }
        finally
        {
            _busy = false;
            UpdateState();
        }
    }

    private async Task RunSimulatedPurchaseAsync(MockPurchaseBehavior behavior, string pendingMessage)
    {
        var mock = _services.MockProvider;
        if (mock == null || !Entitlement.IsSimulation)
        {
            SetMessage("Development simulation is not active.", "WarningBrush");
            return;
        }

        mock.NextBehavior = behavior;
        await RunPurchaseAsync(pendingMessage);
        mock.NextBehavior = MockPurchaseBehavior.Succeed;
    }

    private async void SimSuccess_Click(object sender, RoutedEventArgs e) =>
        await RunSimulatedPurchaseAsync(MockPurchaseBehavior.Succeed, "Simulating a successful purchase…");

    private async void SimCancel_Click(object sender, RoutedEventArgs e) =>
        await RunSimulatedPurchaseAsync(MockPurchaseBehavior.Cancel, "Simulating a cancelled purchase…");

    private async void SimNetwork_Click(object sender, RoutedEventArgs e) =>
        await RunSimulatedPurchaseAsync(MockPurchaseBehavior.NetworkError, "Simulating a network failure…");

    private async void SimUnverified_Click(object sender, RoutedEventArgs e) =>
        await RunSimulatedPurchaseAsync(MockPurchaseBehavior.SucceedsButUnverified, "Simulating an unverifiable 'success'…");

    private async void SimReset_Click(object sender, RoutedEventArgs e)
    {
        if (_busy)
        {
            return;
        }

        var mock = _services.MockProvider;
        if (mock == null)
        {
            return;
        }

        _busy = true;
        UpdateState();
        try
        {
            mock.ResetEntitlement();
            await Entitlement.RefreshEntitlementAsync();
            SetMessage("Simulated entitlement reset. Free mode is active again.", "AccentTextBrush");
        }
        catch (Exception ex)
        {
            LogService.Error("Simulation reset failed", ex);
        }
        finally
        {
            _busy = false;
            UpdateState();
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private void Privacy_Click(object sender, RoutedEventArgs e) => ShellHelper.OpenLocalFile(AppPaths.PrivacyPolicyFile);

    private void AdsPrivacy_Click(object sender, RoutedEventArgs e) => ShellHelper.OpenUrl(_services.Config.AdsJumboPrivacyUrl);

    protected override void OnClosed(EventArgs e)
    {
        _services.Entitlement.Changed -= OnEntitlementChanged;
        base.OnClosed(e);
    }
}
