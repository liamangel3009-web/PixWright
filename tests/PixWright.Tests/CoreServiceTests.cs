using PixWright.Core;
using PixWright.Core.Advertising;
using PixWright.Core.Models;
using PixWright.Core.Monetization;
using PixWright.Core.Services;
using Xunit;

namespace PixWright.Tests;

public sealed class SettingsAndImportTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "PixWrightTests", Guid.NewGuid().ToString("N"));

    public SettingsAndImportTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    [Fact]
    public void Settings_RoundTripPersistsAllValues()
    {
        string file = Path.Combine(_root, "settings.json");
        var service = new SettingsService(file);
        Assert.False(File.Exists(file));
        Assert.Equal(80, service.Current.DefaultQuality);
        Assert.Equal(AdConsentStatus.Unknown, service.Current.AdConsent);
        Assert.True(service.Current.PreserveAspectRatio);
        Assert.False(service.Current.AllowUpscaling);
        Assert.False(service.Current.DevelopmentSimulationEnabled);

        int changeEvents = 0;
        service.Changed += (_, _) => changeEvents++;
        service.Update(s =>
        {
            s.Theme = ThemeMode.Dark;
            s.DefaultFormat = ImageFormat.Webp;
            s.DefaultQuality = 73;
            s.DefaultResize = DefaultResizeBehavior.FullHd;
            s.AllowUpscaling = true;
            s.PreserveAspectRatio = false;
            s.OutputFolder = Path.Combine(_root, "out folder čšž");
            s.AdConsent = AdConsentStatus.Granted;
            s.AdConsentTimestampUtc = "2026-12-25T10:00:00Z";
            s.AdConsentRegion = "SI";
            s.BackgroundHex = "#00FF00";
            s.DevelopmentSimulationEnabled = true;
        });

        Assert.True(File.Exists(file));
        Assert.Equal(1, changeEvents);

        var reloaded = new SettingsService(file);
        Assert.Equal(ThemeMode.Dark, reloaded.Current.Theme);
        Assert.Equal(ImageFormat.Webp, reloaded.Current.DefaultFormat);
        Assert.Equal(73, reloaded.Current.DefaultQuality);
        Assert.Equal(DefaultResizeBehavior.FullHd, reloaded.Current.DefaultResize);
        Assert.True(reloaded.Current.AllowUpscaling);
        Assert.False(reloaded.Current.PreserveAspectRatio);
        Assert.Equal(Path.Combine(_root, "out folder čšž"), reloaded.Current.OutputFolder);
        Assert.Equal(AdConsentStatus.Granted, reloaded.Current.AdConsent);
        Assert.Equal("2026-12-25T10:00:00Z", reloaded.Current.AdConsentTimestampUtc);
        Assert.Equal("SI", reloaded.Current.AdConsentRegion);
        Assert.Equal("#00FF00", reloaded.Current.BackgroundHex);
        Assert.True(reloaded.Current.DevelopmentSimulationEnabled);
    }

    [Fact]
    public void Settings_CorruptFileFallsBackToDefaultsAndCreatesBackup()
    {
        string file = Path.Combine(_root, "settings.json");
        File.WriteAllText(file, "{ this is not valid json !!!");
        var service = new SettingsService(file);
        Assert.Equal(ThemeMode.Light, service.Current.Theme);
        Assert.Equal(80, service.Current.DefaultQuality);
        Assert.Equal(AdConsentStatus.Unknown, service.Current.AdConsent);
        Assert.True(File.Exists(file + ".corrupt"));
    }

    [Fact]
    public void Settings_NormalizeClampsInvalidValues()
    {
        var s = new AppSettings
        {
            DefaultQuality = 500,
            BackgroundHex = "green",
            OutputFolder = "   ",
            AdConsent = (AdConsentStatus)99
        };
        s.Normalize();
        Assert.Equal(100, s.DefaultQuality);
        Assert.Equal("#FFFFFF", s.BackgroundHex);
        Assert.Equal(AppPaths.DefaultOutputFolder, s.OutputFolder);
        Assert.Equal(AdConsentStatus.Unknown, s.AdConsent);

        var low = new AppSettings { DefaultQuality = -5 };
        low.Normalize();
        Assert.Equal(1, low.DefaultQuality);
    }

    [Fact]
    public void Import_NonRecursiveByDefault_NeverScansNestedOrUnrelatedFolders()
    {
        string folder = Path.Combine(_root, "folder");
        string nested = Path.Combine(folder, "nested");
        Directory.CreateDirectory(folder);
        Directory.CreateDirectory(nested);
        string img1 = TestImageFactory.CreateSample(folder, "a.jpg", ImageFormat.Jpg, 32, 32);
        string img2 = TestImageFactory.CreateSample(folder, "čšž b.PNG", ImageFormat.Png, 32, 32);
        File.WriteAllText(Path.Combine(folder, "notes.txt"), "not an image");
        File.WriteAllText(Path.Combine(folder, "vector.svg"), "<svg/>");
        string nestedImg = TestImageFactory.CreateSample(nested, "nested.jpg", ImageFormat.Jpg, 32, 32);

        var import = new ImportService();
        ImportExpansion top = import.ExpandPaths([folder], includeSubfolders: false);
        Assert.Equal(2, top.Files.Count);
        Assert.Contains(Path.GetFullPath(img1), top.Files);
        Assert.Contains(Path.GetFullPath(img2), top.Files);
        Assert.DoesNotContain(Path.GetFullPath(nestedImg), top.Files);

        ImportExpansion deep = import.ExpandPaths([folder], includeSubfolders: true);
        Assert.Equal(3, deep.Files.Count);
        Assert.Contains(Path.GetFullPath(nestedImg), deep.Files);
    }

    [Fact]
    public void Import_DeduplicatesAndReportsUnsupportedAndMissingPaths()
    {
        string img = TestImageFactory.CreateSample(_root, "one.webp", ImageFormat.Webp, 32, 32);
        string txt = Path.Combine(_root, "readme.txt");
        File.WriteAllText(txt, "text");
        string missing = Path.Combine(_root, "does-not-exist.jpg");

        var import = new ImportService();
        ImportExpansion result = import.ExpandPaths([img, img, txt, missing], includeSubfolders: false);

        Assert.Single(result.Files);
        Assert.Equal(Path.GetFullPath(img), result.Files[0]);
        Assert.Equal(1, result.UnsupportedFileCount);
        Assert.Single(result.Warnings);
        Assert.Contains("no longer exists", result.Warnings[0]);
    }
}

public sealed class AdvertisingTests
{
    [Fact]
    public void FreeMode_WithoutLiveConfigAndWithConsent_ShowsDevelopmentPlaceholder()
    {
        var state = AdPolicy.Evaluate(new AdPolicyContext(false, false, AdConsentStatus.Granted, LiveAdsConfigured: false, RuntimeAvailable: true));
        Assert.Equal(AdSlotState.DevelopmentPlaceholder, state);
        Assert.True(AdPolicy.IsSlotVisible(state));
        Assert.False(AdPolicy.IsAdNetworkActive(state));
    }

    [Fact]
    public void NoConsent_NeverLoadsAds()
    {
        var unknown = AdPolicy.Evaluate(new AdPolicyContext(false, false, AdConsentStatus.Unknown, LiveAdsConfigured: true, RuntimeAvailable: true));
        Assert.Equal(AdSlotState.NeedsConsent, unknown);
        Assert.False(AdPolicy.IsAdNetworkActive(unknown));

        var denied = AdPolicy.Evaluate(new AdPolicyContext(false, false, AdConsentStatus.Denied, LiveAdsConfigured: true, RuntimeAvailable: true));
        Assert.Equal(AdSlotState.ConsentDeclined, denied);
        Assert.False(AdPolicy.IsAdNetworkActive(denied));
        Assert.False(AdPolicy.IsSlotVisible(denied));
    }

    [Fact]
    public void LiveAds_LoadOnlyWithConsentRuntimeAndFreeMode()
    {
        var ready = AdPolicy.Evaluate(new AdPolicyContext(false, false, AdConsentStatus.Granted, LiveAdsConfigured: true, RuntimeAvailable: true));
        Assert.Equal(AdSlotState.ReadyToLoad, ready);
        Assert.True(AdPolicy.IsAdNetworkActive(ready));

        var noRuntime = AdPolicy.Evaluate(new AdPolicyContext(false, false, AdConsentStatus.Granted, LiveAdsConfigured: true, RuntimeAvailable: false));
        Assert.Equal(AdSlotState.HiddenRuntimeMissing, noRuntime);
        Assert.False(AdPolicy.IsSlotVisible(noRuntime));
    }

    [Fact]
    public void PremiumAndProcessing_HideBannerRegardlessOfOtherState()
    {
        Assert.Equal(AdSlotState.HiddenPremium,
            AdPolicy.Evaluate(new AdPolicyContext(true, false, AdConsentStatus.Granted, true, true)));
        Assert.Equal(AdSlotState.HiddenPremium,
            AdPolicy.Evaluate(new AdPolicyContext(true, true, AdConsentStatus.Unknown, false, true)));
        Assert.Equal(AdSlotState.HiddenProcessing,
            AdPolicy.Evaluate(new AdPolicyContext(false, true, AdConsentStatus.Granted, true, true)));
        Assert.Equal(AdSlotState.HiddenProcessing,
            AdPolicy.Evaluate(new AdPolicyContext(false, true, AdConsentStatus.Granted, false, true)));
        Assert.False(AdPolicy.IsSlotVisible(AdSlotState.HiddenProcessing));
        Assert.False(AdPolicy.IsSlotVisible(AdSlotState.HiddenPremium));
    }

    [Fact]
    public void NoAdAndNetworkFailureStates_HideSlotAndAreNotNetworkActive()
    {
        Assert.False(AdPolicy.IsSlotVisible(AdSlotState.HiddenNoAd));
        Assert.False(AdPolicy.IsSlotVisible(AdSlotState.HiddenNetworkUnavailable));
        Assert.True(AdPolicy.IsSlotVisible(AdSlotState.Loaded));
        Assert.False(AdPolicy.IsAdNetworkActive(AdSlotState.HiddenNoAd));
        Assert.False(AdPolicy.IsAdNetworkActive(AdSlotState.HiddenNetworkUnavailable));
    }

    [Fact]
    public void PublisherDisabledAds_HideSlotWithoutConsentOrRequests()
    {
        Assert.Equal(AdSlotState.HiddenPublisherDisabled,
            AdPolicy.Evaluate(new AdPolicyContext(false, false, AdConsentStatus.Unknown, true, true, AdsEnabled: false)));
        Assert.Equal(AdSlotState.HiddenPublisherDisabled,
            AdPolicy.Evaluate(new AdPolicyContext(false, false, AdConsentStatus.Granted, true, true, AdsEnabled: false)));
        Assert.Equal(AdSlotState.HiddenPublisherDisabled,
            AdPolicy.Evaluate(new AdPolicyContext(false, false, AdConsentStatus.Denied, true, true, AdsEnabled: false)));
        Assert.False(AdPolicy.IsSlotVisible(AdSlotState.HiddenPublisherDisabled));
        Assert.False(AdPolicy.IsAdNetworkActive(AdSlotState.HiddenPublisherDisabled));
    }

    [Fact]
    public void DirectEditionFlags_DisableAdsAndStoreEvenWithRealIds()
    {
        var disabledAds = new AdvertisingConfig { Enabled = false, AppId = "9ABCDEF12345", ActivationApproved = true };
        Assert.False(disabledAds.IsLiveConfigured);
        var disabledStore = new StoreConfig { Enabled = false, ProductId = "9ABCDEF12345" };
        Assert.False(disabledStore.IsConfigured);
        Assert.True(new AdvertisingConfig { AppId = "9ABCDEF12345", ActivationApproved = true }.IsLiveConfigured);
        Assert.True(new StoreConfig { ProductId = "9ABCDEF12345" }.IsConfigured);
    }

    [Fact]
    public void AdUrlBuilder_BuildsEscapedAdsJumboUrlAndValidatesTemplate()
    {
        var config = new AdvertisingConfig { AppId = "abc 123&x", BannerSize = "728x90", ActivationApproved = true };
        Assert.True(config.IsLiveConfigured);
        Assert.Equal("https://adsjumbo.com/ad.php?size=728x90&app=abc%20123%26x", AdUrlBuilder.Build(config));

        var invalid = new AdvertisingConfig { AdPageUrlTemplate = "ftp://bad/{appId}/{size}" };
        Assert.Throws<InvalidOperationException>(() => AdUrlBuilder.Build(invalid));

        Assert.False(new AdvertisingConfig().IsLiveConfigured);
        var unapproved = new AdvertisingConfig { AppId = "9ABCDEF12345", ActivationApproved = false };
        Assert.False(unapproved.IsLiveConfigured);
    }

    [Fact]
    public void AdNavigationPolicy_OnlyAllowsProviderHostsInsideWebView()
    {
        var config = new AdvertisingConfig { AppId = "9ABCDEF12345", ActivationApproved = true };
        Assert.True(AdUrlBuilder.IsAllowedInsideWebView(new Uri("https://adsjumbo.com/ad.php?size=728x90&app=9ABCDEF12345"), config));
        Assert.True(AdUrlBuilder.IsAllowedInsideWebView(new Uri("https://cdn.adsjumbo.com/frame"), config));
        Assert.True(AdUrlBuilder.IsAllowedInsideWebView(new Uri("about:blank"), config));
        Assert.False(AdUrlBuilder.IsAllowedInsideWebView(new Uri("https://advertiser.example/landing"), config));
        Assert.False(AdUrlBuilder.IsAllowedInsideWebView(new Uri("https://adsjumbo.com.evil.example/"), config));
        Assert.False(AdUrlBuilder.IsAllowedInsideWebView(new Uri("file:///C:/Windows/System32/calc.exe"), config));
        Assert.False(AdUrlBuilder.IsAllowedInsideWebView(new Uri("javascript:alert(1)"), config));
    }

    [Fact]
    public void ConfigService_LoadsValidConfigAndFallsBackSafely()
    {
        string dir = Path.Combine(Path.GetTempPath(), "PixWrightTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string path = Path.Combine(dir, "config.json");
            File.WriteAllText(path, """
            {
              "advertising": { "appId": "TEST_LOCAL_ONLY", "activationApproved": true, "adPageUrlTemplate": "http://127.0.0.1:8765/ad.php?size={size}&app={appId}", "refreshSeconds": 1 },
              "store": { "productId": "9ABCDEF12345", "displayPrice": "€1.99" },
              "supportEmail": "support@example.com"
            }
            """);
            AppConfig config = ConfigService.Load(path);
            Assert.True(config.Advertising.IsLiveConfigured);
            Assert.Equal(30, config.Advertising.RefreshSeconds);
            Assert.True(config.Store.IsConfigured);
            Assert.Equal("9ABCDEF12345", config.Store.ProductId);

            AppConfig fallback = ConfigService.Load(Path.Combine(dir, "missing.json"));
            Assert.False(fallback.Advertising.IsLiveConfigured);
            Assert.False(fallback.Store.IsConfigured);
            Assert.Equal("€1.99", fallback.Store.DisplayPrice);

            string badPath = Path.Combine(dir, "bad.json");
            File.WriteAllText(badPath, "not json");
            AppConfig bad = ConfigService.Load(badPath);
            Assert.False(bad.Advertising.IsLiveConfigured);
            Assert.False(bad.Store.IsConfigured);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    [Theory]
    [InlineData("SI", true)]
    [InlineData("DE", true)]
    [InlineData("FR", true)]
    [InlineData("GB", true)]
    [InlineData("CH", true)]
    [InlineData("US", false)]
    [InlineData("", false)]
    public void PrivacyRegions_IdentifiesEnhancedConsentNoticeRegions(string region, bool expected)
    {
        Assert.Equal(expected, PrivacyRegions.HasEnhancedConsentNotice(region));
    }
}

public sealed class MonetizationTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "PixWrightTests", Guid.NewGuid().ToString("N"));

    public MonetizationTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    private sealed class FakeStoreProvider : IStorePurchaseProvider
    {
        public string ProviderName => "Fake Store";
        public bool IsSimulation { get; set; }
        public StoreEntitlementResult Entitlement { get; set; } = StoreEntitlementResult.NotOwned("Not owned");
        public Queue<PurchaseAttemptResult> PurchaseResults { get; } = new();
        public int CheckCalls { get; private set; }
        public int PurchaseCalls { get; private set; }
        public Exception? ThrowOnCheck { get; set; }

        public Task<StoreEntitlementResult> CheckEntitlementAsync(CancellationToken cancellationToken = default)
        {
            CheckCalls++;
            if (ThrowOnCheck != null) throw ThrowOnCheck;
            return Task.FromResult(Entitlement);
        }

        public Task<PurchaseAttemptResult> PurchaseAsync(CancellationToken cancellationToken = default)
        {
            PurchaseCalls++;
            return Task.FromResult(PurchaseResults.Count > 0
                ? PurchaseResults.Dequeue()
                : new PurchaseAttemptResult(PurchaseAttemptStatus.Failed, "No queued result"));
        }
    }

    [Fact]
    public void StartupEntitlement_OwnedUnlocks_NotOwnedDoesNot()
    {
        var owned = new FakeStoreProvider { Entitlement = StoreEntitlementResult.Owned("owned") };
        var service = new EntitlementService(owned);
        Assert.False(service.IsPremium);
        StoreEntitlementResult result = service.RefreshEntitlementAsync().GetAwaiter().GetResult();
        Assert.Equal(StoreEntitlementStatus.Owned, result.Status);
        Assert.True(service.IsPremium);
        Assert.StartsWith("Premium active", service.StatusMessage);

        var notOwned = new FakeStoreProvider { Entitlement = StoreEntitlementResult.NotOwned("no") };
        var service2 = new EntitlementService(notOwned);
        service2.RefreshEntitlementAsync().GetAwaiter().GetResult();
        Assert.False(service2.IsPremium);
        Assert.Equal("Free version", service2.StatusMessage);
    }

    [Fact]
    public void TemporaryStoreFailure_DoesNotRevokePreviouslyVerifiedPremium()
    {
        var provider = new FakeStoreProvider { Entitlement = StoreEntitlementResult.Owned("owned") };
        var service = new EntitlementService(provider);
        service.RefreshEntitlementAsync().GetAwaiter().GetResult();
        Assert.True(service.IsPremium);

        provider.Entitlement = StoreEntitlementResult.Unavailable("store offline");
        service.RefreshEntitlementAsync().GetAwaiter().GetResult();
        Assert.True(service.IsPremium);

        provider.ThrowOnCheck = new InvalidOperationException("boom");
        service.RefreshEntitlementAsync().GetAwaiter().GetResult();
        Assert.True(service.IsPremium);
    }

    [Fact]
    public void PurchaseSucceeded_RequiresVerifiedEntitlementBeforeUnlocking()
    {
        var provider = new FakeStoreProvider { Entitlement = StoreEntitlementResult.NotOwned("not yet") };
        provider.PurchaseResults.Enqueue(new PurchaseAttemptResult(PurchaseAttemptStatus.Succeeded, "success"));
        var service = new EntitlementService(provider);

        // Purchase says Succeeded, but verification still returns NotOwned: must stay locked.
        PurchaseFlowResult failedVerify = service.PurchaseAsync().GetAwaiter().GetResult();
        Assert.Equal(PurchaseAttemptStatus.Succeeded, failedVerify.Status);
        Assert.False(failedVerify.Success);
        Assert.False(failedVerify.EntitlementVerified);
        Assert.False(failedVerify.PremiumActive);
        Assert.False(service.IsPremium);
        Assert.Contains("could not verify", failedVerify.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, provider.CheckCalls);

        // Now the Store reports the active license; a restore/refresh unlocks.
        provider.Entitlement = StoreEntitlementResult.Owned("owned");
        StoreEntitlementResult restored = service.RefreshEntitlementAsync().GetAwaiter().GetResult();
        Assert.Equal(StoreEntitlementStatus.Owned, restored.Status);
        Assert.True(service.IsPremium);
    }

    [Fact]
    public void PurchaseSucceeded_AndVerified_UnlocksPremium()
    {
        var provider = new FakeStoreProvider { Entitlement = StoreEntitlementResult.NotOwned("before") };
        provider.PurchaseResults.Enqueue(new PurchaseAttemptResult(PurchaseAttemptStatus.Succeeded, "success"));
        var service = new EntitlementService(provider);

        var checkTask = Task.Run(async () =>
        {
            // Flip entitlement on just before verification happens.
            await Task.Delay(20);
            provider.Entitlement = StoreEntitlementResult.Owned("owned");
        });

        // Because PurchaseAsync checks entitlement immediately after purchase, use a provider that flips during check.
        provider.PurchaseResults.Clear();
        var flipping = new FlippingProvider();
        var service2 = new EntitlementService(flipping);
        PurchaseFlowResult result = service2.PurchaseAsync().GetAwaiter().GetResult();
        checkTask.GetAwaiter().GetResult();

        Assert.True(result.Success);
        Assert.True(result.EntitlementVerified);
        Assert.True(result.PremiumActive);
        Assert.True(service2.IsPremium);
        Assert.Contains("verified", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AlreadyPurchased_WithVerifiedEntitlement_Unlocks()
    {
        var provider = new FakeStoreProvider { Entitlement = StoreEntitlementResult.Owned("owned") };
        provider.PurchaseResults.Enqueue(new PurchaseAttemptResult(PurchaseAttemptStatus.AlreadyPurchased, "already owned"));
        var service = new EntitlementService(provider);
        PurchaseFlowResult result = service.PurchaseAsync().GetAwaiter().GetResult();
        Assert.Equal(PurchaseAttemptStatus.AlreadyPurchased, result.Status);
        Assert.True(result.Success);
        Assert.True(result.PremiumActive);
        Assert.True(service.IsPremium);
    }

    [Fact]
    public void PurchaseSucceeded_ButVerificationUnavailable_DoesNotUnlock()
    {
        var provider = new FakeStoreProvider { Entitlement = StoreEntitlementResult.Unavailable("offline") };
        provider.PurchaseResults.Enqueue(new PurchaseAttemptResult(PurchaseAttemptStatus.Succeeded, "success"));
        var service = new EntitlementService(provider);
        PurchaseFlowResult result = service.PurchaseAsync().GetAwaiter().GetResult();
        Assert.False(result.Success);
        Assert.False(result.PremiumActive);
        Assert.False(service.IsPremium);
    }

    [Fact]
    public void CancelledPurchase_IsHandledAndNeverUnlocks()
    {
        var provider = new FakeStoreProvider();
        provider.PurchaseResults.Enqueue(new PurchaseAttemptResult(PurchaseAttemptStatus.Cancelled, "cancelled"));
        var service = new EntitlementService(provider);
        PurchaseFlowResult result = service.PurchaseAsync().GetAwaiter().GetResult();
        Assert.Equal(PurchaseAttemptStatus.Cancelled, result.Status);
        Assert.False(result.Success);
        Assert.False(service.IsPremium);
        Assert.Contains("cancelled", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("No charge", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, provider.CheckCalls);
    }

    [Fact]
    public void NetworkErrorAndNotConfigured_AreHandledGracefullyWithoutUnlocking()
    {
        var provider = new FakeStoreProvider();
        provider.PurchaseResults.Enqueue(new PurchaseAttemptResult(PurchaseAttemptStatus.NetworkError, "net"));
        provider.PurchaseResults.Enqueue(new PurchaseAttemptResult(PurchaseAttemptStatus.NotConfigured, "Product ID is not configured."));
        var service = new EntitlementService(provider);

        PurchaseFlowResult net = service.PurchaseAsync().GetAwaiter().GetResult();
        Assert.False(net.Success);
        Assert.False(service.IsPremium);
        Assert.Contains("internet", net.Message, StringComparison.OrdinalIgnoreCase);

        PurchaseFlowResult notConfigured = service.PurchaseAsync().GetAwaiter().GetResult();
        Assert.Equal(PurchaseAttemptStatus.NotConfigured, notConfigured.Status);
        Assert.False(notConfigured.Success);
        Assert.False(service.IsPremium);
        Assert.Contains("not configured", notConfigured.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void StoreProviderException_IsHandledAndNeverUnlocks()
    {
        var provider = new FlippingProvider { ThrowOnPurchase = new InvalidOperationException("store crash") };
        var service = new EntitlementService(provider);
        PurchaseFlowResult result = service.PurchaseAsync().GetAwaiter().GetResult();
        Assert.False(result.Success);
        Assert.False(service.IsPremium);
        Assert.Equal(PurchaseAttemptStatus.Failed, result.Status);
    }

    [Fact]
    public void DevelopmentMockProvider_SimulationFlowsWorkAndPersist()
    {
        string stateFile = Path.Combine(_root, "dev-entitlement.json");
        var mock = new DevelopmentMockStoreProvider(stateFile);
        var service = new EntitlementService(mock);
        Assert.True(service.IsSimulation);

        // Cancel does not unlock.
        mock.NextBehavior = MockPurchaseBehavior.Cancel;
        PurchaseFlowResult cancelled = service.PurchaseAsync().GetAwaiter().GetResult();
        Assert.False(cancelled.Success);
        Assert.False(service.IsPremium);

        // Network error does not unlock.
        mock.NextBehavior = MockPurchaseBehavior.NetworkError;
        PurchaseFlowResult netError = service.PurchaseAsync().GetAwaiter().GetResult();
        Assert.Equal(PurchaseAttemptStatus.NetworkError, netError.Status);
        Assert.False(service.IsPremium);

        // Purchase reported success but no entitlement exists: must stay locked.
        mock.NextBehavior = MockPurchaseBehavior.SucceedsButUnverified;
        PurchaseFlowResult unverified = service.PurchaseAsync().GetAwaiter().GetResult();
        Assert.False(unverified.Success);
        Assert.False(unverified.EntitlementVerified);
        Assert.False(service.IsPremium);

        // Real simulation path: writes simulated entitlement then verification succeeds.
        mock.NextBehavior = MockPurchaseBehavior.Succeed;
        PurchaseFlowResult success = service.PurchaseAsync().GetAwaiter().GetResult();
        Assert.True(success.Success);
        Assert.True(success.EntitlementVerified);
        Assert.True(service.IsPremium);
        Assert.True(File.Exists(stateFile));

        // Entitlement persists across a simulated restart.
        var mockAfterRestart = new DevelopmentMockStoreProvider(stateFile);
        var serviceAfterRestart = new EntitlementService(mockAfterRestart);
        serviceAfterRestart.RefreshEntitlementAsync().GetAwaiter().GetResult();
        Assert.True(serviceAfterRestart.IsPremium);

        mockAfterRestart.ResetEntitlement();
        serviceAfterRestart.RefreshEntitlementAsync().GetAwaiter().GetResult();
        Assert.False(serviceAfterRestart.IsPremium);
    }

    [Fact]
    public void SwitchProvider_ResetsPremiumAndChecksNewProvider()
    {
        var fake = new FakeStoreProvider { Entitlement = StoreEntitlementResult.Owned("owned") };
        var service = new EntitlementService(fake);
        service.RefreshEntitlementAsync().GetAwaiter().GetResult();
        Assert.True(service.IsPremium);

        var mock = new DevelopmentMockStoreProvider(Path.Combine(_root, "mock.json"));
        service.SwitchProviderAsync(mock).GetAwaiter().GetResult();
        Assert.True(service.IsSimulation);
        Assert.False(service.IsPremium);
    }

    [Fact]
    public void ProductionStoreProvider_WithPlaceholderProductId_NeverUnlocksOrCallsStore()
    {
        var config = new StoreConfig();
        Assert.False(config.IsConfigured);
        var provider = new StorePurchaseProvider(config, IntPtr.Zero);
        Assert.False(provider.IsSimulation);

        StoreEntitlementResult check = provider.CheckEntitlementAsync().GetAwaiter().GetResult();
        Assert.Equal(StoreEntitlementStatus.ProductNotConfigured, check.Status);
        Assert.False(check.IsOwned);

        var service = new EntitlementService(provider);
        service.RefreshEntitlementAsync().GetAwaiter().GetResult();
        Assert.False(service.IsPremium);

        PurchaseFlowResult purchase = service.PurchaseAsync().GetAwaiter().GetResult();
        Assert.Equal(PurchaseAttemptStatus.NotConfigured, purchase.Status);
        Assert.False(purchase.Success);
        Assert.False(service.IsPremium);
        Assert.Contains("not configured", purchase.Message, StringComparison.OrdinalIgnoreCase);
    }

    private sealed class FlippingProvider : IStorePurchaseProvider
    {
        public string ProviderName => "Flipping Fake Store";
        public bool IsSimulation => false;
        public Exception? ThrowOnPurchase { get; set; }

        public Task<StoreEntitlementResult> CheckEntitlementAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(StoreEntitlementResult.Owned("owned after purchase"));

        public Task<PurchaseAttemptResult> PurchaseAsync(CancellationToken cancellationToken = default)
        {
            if (ThrowOnPurchase != null) throw ThrowOnPurchase;
            return Task.FromResult(new PurchaseAttemptResult(PurchaseAttemptStatus.Succeeded, "success"));
        }
    }
}
