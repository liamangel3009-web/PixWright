using PixWright.Core.Services;
using Windows.Services.Store;
using WinRT.Interop;

namespace PixWright.Core.Monetization;

/// <summary>
/// PRODUCTION purchase provider backed by the official Microsoft Store APIs
/// (Windows.Services.Store.StoreContext). Entitlement is always read from the
/// Store's durable add-on licenses, never from a local flag or button click.
/// </summary>
public sealed class StorePurchaseProvider : IStorePurchaseProvider
{
    private readonly StoreConfig _config;
    private readonly Func<IntPtr> _windowHandleProvider;
    private readonly object _contextGate = new();
    private StoreContext? _context;

    public StorePurchaseProvider(StoreConfig config, IntPtr windowHandle)
        : this(config, () => windowHandle)
    {
    }

    public StorePurchaseProvider(StoreConfig config, Func<IntPtr> windowHandleProvider)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _windowHandleProvider = windowHandleProvider ?? (() => IntPtr.Zero);
    }

    public string ProviderName => "Microsoft Store";
    public bool IsSimulation => false;

    public string ProductId => _config.ProductId?.Trim() ?? string.Empty;

    public async Task<StoreEntitlementResult> CheckEntitlementAsync(CancellationToken cancellationToken = default)
    {
        if (!_config.IsConfigured)
        {
            return StoreEntitlementResult.NotConfigured(
                "The Microsoft Store add-on ID is not configured yet. Premium purchases are disabled until the real Store ID is entered in pixwright.config.json.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            StoreContext context = GetContext();
            StoreAppLicense license = await context.GetAppLicenseAsync();
            if (license == null)
            {
                return new StoreEntitlementResult(StoreEntitlementStatus.Unknown, "The Microsoft Store did not return license information.");
            }

            bool owned = false;
            string productId = ProductId;

            if (license.AddOnLicenses != null)
            {
                if (license.AddOnLicenses.TryGetValue(productId, out StoreLicense? addOn) && addOn != null && addOn.IsActive)
                {
                    owned = true;
                }
                else
                {
                    foreach (KeyValuePair<string, StoreLicense> item in license.AddOnLicenses)
                    {
                        StoreLicense? candidate = item.Value;
                        if (candidate != null && candidate.IsActive &&
                            (string.Equals(item.Key, productId, StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(candidate.InAppOfferToken, productId, StringComparison.OrdinalIgnoreCase)))
                        {
                            owned = true;
                            break;
                        }
                    }
                }
            }

            return owned
                ? StoreEntitlementResult.Owned("Microsoft Store entitlement verified: PixWright Premium is active.")
                : StoreEntitlementResult.NotOwned("No active PixWright Premium entitlement was found for this Microsoft account.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            LogService.Error("Microsoft Store entitlement check failed", ex);
            return StoreEntitlementResult.Unavailable(
                "Microsoft Store services aren't available right now (or PixWright is not running as a Store-installed package). PixWright still works fully for free.");
        }
    }

    public async Task<PurchaseAttemptResult> PurchaseAsync(CancellationToken cancellationToken = default)
    {
        if (!_config.IsConfigured)
        {
            return new PurchaseAttemptResult(
                PurchaseAttemptStatus.NotConfigured,
                "The Microsoft Store add-on ID is not configured yet. Enter the real Store ID in pixwright.config.json before enabling purchases.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            StoreContext context = GetContext();
            StorePurchaseResult result = await context.RequestPurchaseAsync(ProductId);
            if (result == null)
            {
                return new PurchaseAttemptResult(PurchaseAttemptStatus.Failed, "The Microsoft Store did not return a purchase result.");
            }

            string extendedError = result.ExtendedError?.Message ?? string.Empty;
            return result.Status switch
            {
                StorePurchaseStatus.Succeeded => new PurchaseAttemptResult(PurchaseAttemptStatus.Succeeded, "The Microsoft Store reported a successful purchase."),
                StorePurchaseStatus.AlreadyPurchased => new PurchaseAttemptResult(PurchaseAttemptStatus.AlreadyPurchased, "The Microsoft Store reports this add-on is already owned."),
                StorePurchaseStatus.NotPurchased => new PurchaseAttemptResult(PurchaseAttemptStatus.Cancelled, "The purchase was cancelled or did not complete.", extendedError),
                StorePurchaseStatus.NetworkError => new PurchaseAttemptResult(PurchaseAttemptStatus.NetworkError, "A network error prevented the purchase.", extendedError),
                StorePurchaseStatus.ServerError => new PurchaseAttemptResult(PurchaseAttemptStatus.ServerError, "The Microsoft Store reported a server error.", extendedError),
                _ => new PurchaseAttemptResult(PurchaseAttemptStatus.Failed, "The purchase could not be completed (" + result.Status + ").", extendedError)
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            LogService.Error("Microsoft Store purchase request failed", ex);
            return new PurchaseAttemptResult(PurchaseAttemptStatus.StoreUnavailable,
                "Microsoft Store services aren't available right now. PixWright still works fully for free.", ex.Message);
        }
    }

    private StoreContext GetContext()
    {
        lock (_contextGate)
        {
            if (_context != null)
            {
                return _context;
            }

            StoreContext context = StoreContext.GetDefault();

            // Desktop/WPF apps must tell StoreContext which HWND owns modal Store dialogs.
            IntPtr hwnd = IntPtr.Zero;
            try
            {
                hwnd = _windowHandleProvider();
            }
            catch (Exception)
            {
                // Window handle not available yet; StoreContext can still be used later.
            }

            if (hwnd != IntPtr.Zero)
            {
                try
                {
                    InitializeWithWindow.Initialize(context, hwnd);
                }
                catch (Exception ex)
                {
                    LogService.Warn("Could not initialize StoreContext owner window: " + ex.Message);
                }
            }

            _context = context;
            return context;
        }
    }
}
