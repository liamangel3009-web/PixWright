using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using PixWright.Core;
using PixWright.Core.Advertising;
using PixWright.Core.Models;
using PixWright.Core.Monetization;
using PixWright.Core.Services;

namespace PixWright.Services;

/// <summary>
/// Modular AdsJumbo banner integration using WebView2 + the AdsJumbo web ad page
/// (the officially documented current approach for WPF on .NET 8).
/// Responsibilities: consent/premium/processing gating, loading, hiding on no-ad or
/// network failure, external-browser click handling, and 60-second refresh.
/// </summary>
public sealed class AdvertisingService : IDisposable
{
    private readonly AppConfig _config;
    private readonly SettingsService _settings;
    private readonly EntitlementService _entitlement;
    private readonly DispatcherTimer _refreshTimer;
    private readonly DispatcherTimer _hideTimer;

    private WebView2? _webView;
    private Window? _owner;
    private Dispatcher? _dispatcher;
    private CoreWebView2? _core;
    private bool _coreConfigured;
    private bool _isProcessing;
    private bool _adSessionActive;
    private bool _disposed;
    private int _requestVersion;
    private bool _runtimeAvailable = true;
    private bool _runtimeChecked;
    private bool _lastPremium;
    private AdConsentStatus _lastConsent;
    private DateTime _lastAttemptUtc = DateTime.MinValue;

    private AdSlotState _state = AdSlotState.NeedsConsent;
    private string _detail = string.Empty;

    public AdvertisingService(AppConfig config, SettingsService settings, EntitlementService entitlement)
    {
        _config = config;
        _settings = settings;
        _entitlement = entitlement;
        _lastPremium = entitlement.IsPremium;
        _lastConsent = settings.Current.AdConsent;

        _refreshTimer = new DispatcherTimer();
        _refreshTimer.Tick += OnRefreshTick;
        _hideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
        _hideTimer.Tick += OnHideTimeout;

        _settings.Changed += OnSettingsChanged;
        _entitlement.Changed += OnEntitlementChanged;
    }

    public AdSlotState State => _state;
    public string Detail => _detail;
    public bool IsLiveConfigured => _config.Advertising.IsLiveConfigured;
    public bool IsSimulationActive => _entitlement.IsSimulation;
    public bool IsProcessing => _isProcessing;

    public event EventHandler? StateChanged;

    public void Attach(WebView2 webView, Window owner)
    {
        _webView = webView;
        _owner = owner;
        _dispatcher = owner.Dispatcher;
        _webView.Visibility = Visibility.Collapsed;

        // Configure the dedicated WebView2 profile before the control performs any implicit initialization.
        _webView.CreationProperties = new CoreWebView2CreationProperties
        {
            UserDataFolder = AppPaths.WebViewDataDirectory
        };
    }

    public void Start()
    {
        Update();
    }

    public void SetProcessing(bool isProcessing)
    {
        if (_isProcessing == isProcessing)
        {
            return;
        }

        _isProcessing = isProcessing;
        if (!isProcessing)
        {
            // Allow a fresh ad request after processing finishes.
            _adSessionActive = false;
        }

        Update();
    }

    public void NotifyConsentChanged()
    {
        _lastConsent = _settings.Current.AdConsent;
        _adSessionActive = false;
        Update();
    }

    public void OnWindowActivated()
    {
        if (_dispatcher == null || !_dispatcher.CheckAccess())
        {
            return;
        }

        if ((_state is AdSlotState.HiddenNoAd or AdSlotState.HiddenNetworkUnavailable)
            && DateTime.UtcNow - _lastAttemptUtc > TimeSpan.FromSeconds(60)
            && BaseState() == AdSlotState.ReadyToLoad)
        {
            _adSessionActive = false;
            Update();
        }
    }

    public void Update()
    {
        if (_disposed)
        {
            return;
        }

        if (_dispatcher != null && !_dispatcher.CheckAccess())
        {
            _dispatcher.BeginInvoke(new Action(Update));
            return;
        }

        AdSlotState baseState = BaseState();

        if (baseState == AdSlotState.ReadyToLoad)
        {
            if (_adSessionActive)
            {
                // Already loading, loaded, or attempted for the current conditions.
                return;
            }

            StartAdSession();
            return;
        }

        _adSessionActive = false;
        StopAdNetworkActivity();
        SetState(baseState, string.Empty);
    }

    private AdSlotState BaseState()
    {
        AdPolicyContext context = new(
            IsPremium: _entitlement.IsPremium,
            IsProcessing: _isProcessing,
            Consent: _settings.Current.AdConsent,
            LiveAdsConfigured: _config.Advertising.IsLiveConfigured,
            RuntimeAvailable: IsRuntimeAvailable(),
            AdsEnabled: _config.Advertising.Enabled);
        return AdPolicy.Evaluate(context);
    }

    private bool IsRuntimeAvailable()
    {
        if (_runtimeChecked)
        {
            return _runtimeAvailable;
        }

        _runtimeChecked = true;
        try
        {
            string version = CoreWebView2Environment.GetAvailableBrowserVersionString();
            _runtimeAvailable = !string.IsNullOrWhiteSpace(version);
        }
        catch (Exception)
        {
            _runtimeAvailable = false;
        }

        return _runtimeAvailable;
    }

    private void StartAdSession()
    {
        _adSessionActive = true;
        _ = LoadAdAsync();
    }

    private async Task LoadAdAsync()
    {
        int version = ++_requestVersion;
        _webView!.Visibility = Visibility.Collapsed;
        SetState(AdSlotState.ReadyToLoad, "Loading advertisement…");

        try
        {
            if (!await EnsureCoreAsync())
            {
                return;
            }

            if (version != _requestVersion || !_adSessionActive || BaseState() != AdSlotState.ReadyToLoad)
            {
                return;
            }

            string url = AdUrlBuilder.Build(_config.Advertising);
            _lastAttemptUtc = DateTime.UtcNow;
            _hideTimer.Stop();
            _hideTimer.Start();
            LogService.Info("Advertisement request started (consent granted, live configuration active).");
            _core!.Navigate(url);
        }
        catch (WebView2RuntimeNotFoundException ex)
        {
            LogService.Warn("WebView2 runtime not found: " + ex.Message);
            _runtimeAvailable = false;
            _runtimeChecked = true;
            _adSessionActive = false;
            StopTimers();
            HideWebView();
            SetState(AdSlotState.HiddenRuntimeMissing, "WebView2 Runtime is not available.");
        }
        catch (Exception ex)
        {
            LogService.Warn("Ad could not be loaded: " + ex.Message);
            _adSessionActive = true;
            _lastAttemptUtc = DateTime.UtcNow;
            StopTimers();
            HideWebView();
            SetState(AdSlotState.HiddenNetworkUnavailable, "Advertisement unavailable.");
        }
    }

    private async Task<bool> EnsureCoreAsync()
    {
        if (_core != null)
        {
            return true;
        }

        if (_webView == null)
        {
            return false;
        }

        Directory.CreateDirectory(AppPaths.WebViewDataDirectory);
        // CreationProperties (set in Attach) supplies the dedicated user-data folder, so the
        // control's own initialization and this call always use the same environment.
        await _webView.EnsureCoreWebView2Async();

        if (_webView.CoreWebView2 == null)
        {
            return false;
        }

        _core = _webView.CoreWebView2;
        ConfigureCore(_core);
        return true;
    }

    private void ConfigureCore(CoreWebView2 core)
    {
        if (_coreConfigured)
        {
            return;
        }

        _coreConfigured = true;

        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.AreBrowserAcceleratorKeysEnabled = false;
        core.Settings.IsZoomControlEnabled = false;
        core.Settings.IsBuiltInErrorPageEnabled = false;
        core.Settings.IsPasswordAutosaveEnabled = false;
        core.Settings.IsGeneralAutofillEnabled = false;

        core.WebMessageReceived += OnWebMessageReceived;
        core.NewWindowRequested += OnNewWindowRequested;
        core.NavigationStarting += OnNavigationStarting;
        core.NavigationCompleted += OnNavigationCompleted;
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (_dispatcher != null && !_dispatcher.CheckAccess())
        {
            _dispatcher.BeginInvoke(new Action(() => OnWebMessageReceived(sender, e)));
            return;
        }

        if (!_adSessionActive || _state is not (AdSlotState.ReadyToLoad or AdSlotState.Loaded))
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(e.Source)
            && Uri.TryCreate(e.Source, UriKind.Absolute, out Uri? sourceUri)
            && !AdUrlBuilder.IsAllowedInsideWebView(sourceUri, _config.Advertising))
        {
            LogService.Warn("Ignored an ad message from an unexpected origin.");
            return;
        }

        string message;
        try
        {
            message = e.TryGetWebMessageAsString() ?? string.Empty;
        }
        catch (Exception)
        {
            message = string.Empty;
        }

        if (string.IsNullOrWhiteSpace(message))
        {
            try
            {
                // AdsJumbo pages post a JSON object; WebView2 exposes that via WebMessageAsJson.
                message = e.WebMessageAsJson ?? string.Empty;
            }
            catch (Exception)
            {
                message = string.Empty;
            }
        }

        string? eventName = ParseAdEvent(message);
        if (eventName == null)
        {
            return;
        }

        if (string.Equals(eventName, "noad", StringComparison.OrdinalIgnoreCase))
        {
            HandleNoAd();
        }
        else if (string.Equals(eventName, "loaded", StringComparison.OrdinalIgnoreCase))
        {
            HandleAdLoaded();
        }
    }

    private static string? ParseAdEvent(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(message);
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("event", out var eventProp)
                && eventProp.ValueKind == JsonValueKind.String)
            {
                return eventProp.GetString();
            }
        }
        catch (JsonException)
        {
            // Some ad pages may deliver a stringified object; fall back to a strict token check.
        }

        if (message.Contains("\"event\":\"noad\"", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("\"noad\"", StringComparison.OrdinalIgnoreCase))
        {
            return "noad";
        }

        if (message.Contains("\"event\":\"loaded\"", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("\"loaded\"", StringComparison.OrdinalIgnoreCase))
        {
            return "loaded";
        }

        return null;
    }

    private void HandleAdLoaded()
    {
        _hideTimer.Stop();
        if (_webView == null)
        {
            return;
        }

        _webView.Visibility = Visibility.Visible;
        LogService.Info("Advertisement loaded event received.");
        SetState(AdSlotState.Loaded, "Advertisement loaded.");

        int seconds = Math.Clamp(_config.Advertising.RefreshSeconds, 30, 3600);
        _refreshTimer.Stop();
        _refreshTimer.Interval = TimeSpan.FromSeconds(seconds);
        _refreshTimer.Start();
    }

    private void HandleNoAd()
    {
        _lastAttemptUtc = DateTime.UtcNow;
        StopTimers();
        HideWebView();
        NavigateToBlank();
        LogService.Info("No advertisement available (noad); banner slot hidden.");
        SetState(AdSlotState.HiddenNoAd, "No advertisement available right now.");
    }

    private void HandleNetworkFailure(string detail)
    {
        _lastAttemptUtc = DateTime.UtcNow;
        StopTimers();
        HideWebView();
        NavigateToBlank();
        LogService.Warn("Advertisement hidden: " + detail);
        SetState(AdSlotState.HiddenNetworkUnavailable, detail);
    }

    private void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(e.Uri) || e.Uri.Equals("about:blank", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out Uri? uri))
        {
            e.Cancel = true;
            return;
        }

        if (!AdUrlBuilder.IsAllowedInsideWebView(uri, _config.Advertising))
        {
            e.Cancel = true;
            OpenInBrowser(uri);
        }
    }

    private void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (_dispatcher != null && !_dispatcher.CheckAccess())
        {
            _dispatcher.BeginInvoke(new Action(() => OnNavigationCompleted(sender, e)));
            return;
        }

        if (!_adSessionActive || _state is not (AdSlotState.ReadyToLoad or AdSlotState.Loaded))
        {
            return;
        }

        if (!e.IsSuccess)
        {
            LogService.Warn($"Ad navigation failed: {e.WebErrorStatus}");
            HandleNetworkFailure("Advertisement could not be loaded (network error).");
        }
    }

    private void OnNewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        e.Handled = true;
        if (Uri.TryCreate(e.Uri, UriKind.Absolute, out Uri? uri))
        {
            OpenInBrowser(uri);
        }
    }

    private void OnRefreshTick(object? sender, EventArgs e)
    {
        _refreshTimer.Stop();
        if (_state != AdSlotState.Loaded || _owner == null || !_owner.IsActive || !_adSessionActive)
        {
            return;
        }

        if (BaseState() != AdSlotState.ReadyToLoad || _core == null)
        {
            return;
        }

        try
        {
            string url = AdUrlBuilder.Build(_config.Advertising);
            _lastAttemptUtc = DateTime.UtcNow;
            _hideTimer.Stop();
            _hideTimer.Start();
            _core.Navigate(url);
        }
        catch (Exception ex)
        {
            LogService.Warn("Ad refresh failed: " + ex.Message);
            HandleNetworkFailure("Advertisement could not be refreshed.");
        }
    }

    private void OnHideTimeout(object? sender, EventArgs e)
    {
        _hideTimer.Stop();
        if ((_state is AdSlotState.ReadyToLoad or AdSlotState.Loaded) && _adSessionActive)
        {
            LogService.Warn("Ad request timed out.");
            HandleNetworkFailure("Advertisement request timed out.");
        }
    }

    private void StopAdNetworkActivity()
    {
        StopTimers();
        _requestVersion++;
        HideWebView();
        NavigateToBlank();
    }

    private void StopTimers()
    {
        _refreshTimer.Stop();
        _hideTimer.Stop();
    }

    private void HideWebView()
    {
        if (_webView != null)
        {
            _webView.Visibility = Visibility.Collapsed;
        }
    }

    private void NavigateToBlank()
    {
        if (_core == null)
        {
            return;
        }

        try
        {
            // Stop any ad refresh/network activity while the slot is hidden.
            _core.Navigate("about:blank");
        }
        catch (Exception)
        {
            // Ignore navigation failures while tearing down an ad request.
        }
    }

    private void SetState(AdSlotState state, string detail)
    {
        if (_state == state && _detail == detail)
        {
            return;
        }

        _state = state;
        _detail = detail;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        AdConsentStatus consent = _settings.Current.AdConsent;
        if (consent == _lastConsent)
        {
            return;
        }

        _lastConsent = consent;
        if (_dispatcher != null && !_dispatcher.CheckAccess())
        {
            _dispatcher.BeginInvoke(new Action(() =>
            {
                _adSessionActive = false;
                Update();
            }));
        }
        else
        {
            _adSessionActive = false;
            Update();
        }
    }

    private void OnEntitlementChanged(object? sender, EventArgs e)
    {
        if (_dispatcher != null && !_dispatcher.CheckAccess())
        {
            _dispatcher.BeginInvoke(new Action(HandleEntitlementChangedOnUiThread));
        }
        else
        {
            HandleEntitlementChangedOnUiThread();
        }
    }

    private void HandleEntitlementChangedOnUiThread()
    {
        bool premium = _entitlement.IsPremium;
        if (premium != _lastPremium)
        {
            _lastPremium = premium;
            _adSessionActive = false;
        }

        Update();
    }

    private static void OpenInBrowser(Uri uri)
    {
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            LogService.Warn("Could not open ad link in the default browser: " + ex.Message);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _settings.Changed -= OnSettingsChanged;
        _entitlement.Changed -= OnEntitlementChanged;
        StopTimers();
        _requestVersion++;
        if (_core != null)
        {
            _core.WebMessageReceived -= OnWebMessageReceived;
            _core.NewWindowRequested -= OnNewWindowRequested;
            _core.NavigationStarting -= OnNavigationStarting;
            _core.NavigationCompleted -= OnNavigationCompleted;
        }
    }
}
