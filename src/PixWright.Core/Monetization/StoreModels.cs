namespace PixWright.Core.Monetization;

public enum StoreEntitlementStatus
{
    Unknown,
    NotOwned,
    Owned,
    StoreUnavailable,
    ProductNotConfigured
}

public enum PurchaseAttemptStatus
{
    Succeeded,
    AlreadyPurchased,
    Cancelled,
    NotPurchased,
    NetworkError,
    ServerError,
    NotConfigured,
    StoreUnavailable,
    Failed
}

public sealed record StoreEntitlementResult(StoreEntitlementStatus Status, string Message)
{
    public bool IsOwned => Status == StoreEntitlementStatus.Owned;

    public static StoreEntitlementResult Owned(string message) => new(StoreEntitlementStatus.Owned, message);
    public static StoreEntitlementResult NotOwned(string message) => new(StoreEntitlementStatus.NotOwned, message);
    public static StoreEntitlementResult Unavailable(string message) => new(StoreEntitlementStatus.StoreUnavailable, message);
    public static StoreEntitlementResult NotConfigured(string message) => new(StoreEntitlementStatus.ProductNotConfigured, message);
}

public sealed record PurchaseAttemptResult(PurchaseAttemptStatus Status, string Message, string? ExtendedError = null);

public sealed record PurchaseFlowResult(
    PurchaseAttemptStatus Status,
    bool Success,
    bool PremiumActive,
    bool EntitlementVerified,
    string Message,
    string? ExtendedError = null);

public interface IStorePurchaseProvider
{
    string ProviderName { get; }
    bool IsSimulation { get; }

    Task<StoreEntitlementResult> CheckEntitlementAsync(CancellationToken cancellationToken = default);

    Task<PurchaseAttemptResult> PurchaseAsync(CancellationToken cancellationToken = default);
}
