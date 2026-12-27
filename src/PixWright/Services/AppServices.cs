using System.Windows;
using System.Windows.Interop;
using PixWright.Core;
using PixWright.Core.Imaging;
using PixWright.Core.Monetization;
using PixWright.Core.Services;

namespace PixWright.Services;

/// <summary>
/// Composition root for the WPF client. The production path always creates the real
/// Microsoft Store purchase provider. Only Debug builds compiled with DEV_TEST_MODE
/// can additionally switch to the clearly labelled development simulation provider.
/// </summary>
public sealed class AppServices
{
    private Func<IntPtr> _windowHandleProvider = () => IntPtr.Zero;

    private AppServices(AppConfig config, SettingsService settings)
    {
        Config = config;
        Settings = settings;
        Import = new ImportService();
        Batch = new BatchImageProcessor();

        StoreProvider = new StorePurchaseProvider(config.Store, () => _windowHandleProvider());

#if DEV_TEST_MODE
        IsDevTestBuild = true;
        MockProvider = new DevelopmentMockStoreProvider();
        IStorePurchaseProvider initialProvider = settings.Current.DevelopmentSimulationEnabled ? MockProvider : StoreProvider;
        Entitlement = new EntitlementService(initialProvider);
#else
        IsDevTestBuild = false;
        MockProvider = null;
        Entitlement = new EntitlementService(StoreProvider);
#endif
    }

    public AppConfig Config { get; }
    public SettingsService Settings { get; }
    public ImportService Import { get; }
    public BatchImageProcessor Batch { get; }
    public StorePurchaseProvider StoreProvider { get; }
    public DevelopmentMockStoreProvider? MockProvider { get; }
    public EntitlementService Entitlement { get; private set; }
    public bool IsDevTestBuild { get; }
    public bool IsSimulationActive => Entitlement.IsSimulation;

    public static AppServices Create()
    {
        AppPaths.EnsureDataDirectory();
        var config = ConfigService.Load();
        var settings = new SettingsService();
        return new AppServices(config, settings);
    }

    public void AttachWindow(Window window)
    {
        _windowHandleProvider = () => new WindowInteropHelper(window).Handle;
    }

    /// <summary>Switches between real Microsoft Store entitlements and the development mock. Release builds ignore this.</summary>
    public async Task SetDevSimulationAsync(bool enabled)
    {
#if DEV_TEST_MODE
        if (MockProvider == null)
        {
            return;
        }

        Settings.Update(s => s.DevelopmentSimulationEnabled = enabled);
        if (enabled)
        {
            MockProvider.NextBehavior = MockPurchaseBehavior.Succeed;
            await Entitlement.SwitchProviderAsync(MockProvider);
        }
        else
        {
            await Entitlement.SwitchProviderAsync(StoreProvider);
        }
#else
        await Task.CompletedTask;
#endif
    }
}
