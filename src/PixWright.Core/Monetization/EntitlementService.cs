using PixWright.Core.Services;

namespace PixWright.Core.Monetization;

/// <summary>
/// Single source of truth for Premium state. Premium is enabled only when a purchase
/// provider returns a verified, active entitlement. A purchase button click or a purchase
/// result alone can never unlock Premium.
/// </summary>
public sealed class EntitlementService
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IStorePurchaseProvider _provider;

    public EntitlementService(IStorePurchaseProvider provider)
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
    }

    public IStorePurchaseProvider Provider => _provider;
    public bool IsPremium { get; private set; }
    public bool IsSimulation => _provider.IsSimulation;
    public StoreEntitlementStatus LastStatus { get; private set; } = StoreEntitlementStatus.Unknown;
    public string StatusMessage { get; private set; } = "Free version";
    public DateTimeOffset? LastCheckedUtc { get; private set; }

    public event EventHandler? Changed;

    public async Task<StoreEntitlementResult> RefreshEntitlementAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            StoreEntitlementResult result;
            try
            {
                result = await _provider.CheckEntitlementAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                LogService.Error("Entitlement check failed", ex);
                result = StoreEntitlementResult.Unavailable("Microsoft Store services aren't available right now. PixWright still works fully for free.");
            }

            ApplyEntitlement(result);
            return result;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<PurchaseFlowResult> PurchaseAsync(CancellationToken cancellationToken = default)
    {
        // Deliberately keep the caller's synchronization context: Microsoft Store's
        // RequestPurchaseAsync must be invoked on the UI thread and shows owned modal dialogs.
        await _gate.WaitAsync(cancellationToken);
        try
        {
            PurchaseAttemptResult attempt;
            try
            {
                attempt = await _provider.PurchaseAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                LogService.Error("Purchase request failed", ex);
                attempt = new PurchaseAttemptResult(PurchaseAttemptStatus.Failed, "The purchase could not be completed. PixWright still works fully for free.", ex.Message);
            }

            if (attempt.Status is PurchaseAttemptStatus.Succeeded or PurchaseAttemptStatus.AlreadyPurchased)
            {
                StoreEntitlementResult verification;
                try
                {
                    verification = await _provider.CheckEntitlementAsync(cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    LogService.Error("Post-purchase entitlement verification failed", ex);
                    verification = StoreEntitlementResult.Unavailable("The entitlement could not be verified because Microsoft Store services are unavailable.");
                }

                LastCheckedUtc = DateTimeOffset.UtcNow;
                LastStatus = verification.Status;

                if (verification.Status == StoreEntitlementStatus.Owned)
                {
                    IsPremium = true;
                    StatusMessage = _provider.IsSimulation
                        ? "Premium active (simulated entitlement — development test mode)."
                        : "Premium active — all ads removed forever.";
                    Changed?.Invoke(this, EventArgs.Empty);
                    return new PurchaseFlowResult(
                        attempt.Status,
                        Success: true,
                        PremiumActive: true,
                        EntitlementVerified: true,
                        Message: _provider.IsSimulation
                            ? "Simulated purchase verified. Premium is active in development test mode."
                            : "Purchase verified. PixWright Premium is active — all ads are removed forever.",
                        attempt.ExtendedError);
                }

                if (verification.Status == StoreEntitlementStatus.NotOwned)
                {
                    IsPremium = false;
                    StatusMessage = "Free version";
                }
                else if (!IsPremium)
                {
                    StatusMessage = verification.Message;
                }

                Changed?.Invoke(this, EventArgs.Empty);
                return new PurchaseFlowResult(
                    attempt.Status,
                    Success: false,
                    PremiumActive: IsPremium,
                    EntitlementVerified: false,
                    Message: "The Store reported that the purchase completed, but PixWright could not verify an active entitlement. Premium remains locked. Try Restore purchase once Store services are available.",
                    attempt.ExtendedError);
            }

            string message = attempt.Status switch
            {
                PurchaseAttemptStatus.Cancelled or PurchaseAttemptStatus.NotPurchased =>
                    _provider.IsSimulation ? "Simulated purchase cancelled. Nothing was charged." : "Purchase cancelled. No charge was made.",
                PurchaseAttemptStatus.NetworkError =>
                    "The Microsoft Store could not be reached. Check your internet connection and try again. PixWright still works fully for free.",
                PurchaseAttemptStatus.ServerError =>
                    "The Microsoft Store reported a server error. Please try again later.",
                PurchaseAttemptStatus.NotConfigured =>
                    attempt.Message,
                PurchaseAttemptStatus.StoreUnavailable =>
                    "Microsoft Store services aren't available right now. PixWright still works fully for free.",
                _ => attempt.Message
            };

            if (!IsPremium && attempt.Status is not (PurchaseAttemptStatus.Cancelled or PurchaseAttemptStatus.NotPurchased))
            {
                StatusMessage = message;
            }

            Changed?.Invoke(this, EventArgs.Empty);
            return new PurchaseFlowResult(
                attempt.Status,
                Success: false,
                PremiumActive: IsPremium,
                EntitlementVerified: false,
                Message: message,
                attempt.ExtendedError);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SwitchProviderAsync(IStorePurchaseProvider provider, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(provider);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _provider = provider;
            IsPremium = false;
            LastStatus = StoreEntitlementStatus.Unknown;
            StatusMessage = provider.IsSimulation ? "Development test mode enabled" : "Checking Microsoft Store…";
        }
        finally
        {
            _gate.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
        await RefreshEntitlementAsync(cancellationToken).ConfigureAwait(false);
    }

    private void ApplyEntitlement(StoreEntitlementResult result)
    {
        LastCheckedUtc = DateTimeOffset.UtcNow;
        LastStatus = result.Status;

        switch (result.Status)
        {
            case StoreEntitlementStatus.Owned:
                IsPremium = true;
                StatusMessage = _provider.IsSimulation
                    ? "Premium active (simulated entitlement — development test mode)."
                    : "Premium active — all ads removed forever.";
                break;

            case StoreEntitlementStatus.NotOwned:
                IsPremium = false;
                StatusMessage = "Free version";
                break;

            case StoreEntitlementStatus.ProductNotConfigured:
            case StoreEntitlementStatus.StoreUnavailable:
            case StoreEntitlementStatus.Unknown:
            default:
                // Temporary Store problems never revoke a previously verified Premium entitlement.
                if (!IsPremium)
                {
                    StatusMessage = result.Message;
                }
                break;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }
}
