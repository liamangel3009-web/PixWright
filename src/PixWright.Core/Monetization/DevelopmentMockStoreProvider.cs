using System.Text.Json;
using PixWright.Core.Services;

namespace PixWright.Core.Monetization;

public enum MockPurchaseBehavior
{
    Succeed,
    Cancel,
    NetworkError,
    SucceedsButUnverified
}

/// <summary>
/// DEVELOPMENT TEST MODE ONLY. Simulates the Microsoft Store so purchase flows can be tested
/// without creating real transactions. Production builds never route to this provider.
/// </summary>
public sealed class DevelopmentMockStoreProvider : IStorePurchaseProvider
{
    private readonly string _stateFile;
    private readonly object _gate = new();

    public DevelopmentMockStoreProvider(string? stateFile = null)
    {
        _stateFile = stateFile ?? AppPaths.DevEntitlementFile;
    }

    public string ProviderName => "Development mock provider (simulation only)";
    public bool IsSimulation => true;
    public MockPurchaseBehavior NextBehavior { get; set; } = MockPurchaseBehavior.Succeed;

    public Task<StoreEntitlementResult> CheckEntitlementAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            bool active = ReadActive();
            return Task.FromResult(active
                ? StoreEntitlementResult.Owned("Simulated entitlement active (development test mode).")
                : StoreEntitlementResult.NotOwned("No simulated entitlement."));
        }
    }

    public Task<PurchaseAttemptResult> PurchaseAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            switch (NextBehavior)
            {
                case MockPurchaseBehavior.Cancel:
                    return Task.FromResult(new PurchaseAttemptResult(PurchaseAttemptStatus.Cancelled, "Simulated purchase cancelled."));

                case MockPurchaseBehavior.NetworkError:
                    return Task.FromResult(new PurchaseAttemptResult(PurchaseAttemptStatus.NetworkError, "Simulated network error.", "SIMULATED_NETWORK_ERROR"));

                case MockPurchaseBehavior.SucceedsButUnverified:
                    // Deliberately does not persist an entitlement, so verification must fail and Premium must stay locked.
                    return Task.FromResult(new PurchaseAttemptResult(PurchaseAttemptStatus.Succeeded, "Simulated purchase reported success without an entitlement."));

                case MockPurchaseBehavior.Succeed:
                default:
                    WriteActive(true);
                    return Task.FromResult(new PurchaseAttemptResult(PurchaseAttemptStatus.Succeeded, "Simulated purchase completed (no real payment was made)."));
            }
        }
    }

    public void ResetEntitlement()
    {
        lock (_gate)
        {
            try
            {
                if (File.Exists(_stateFile))
                {
                    File.Delete(_stateFile);
                }
            }
            catch (Exception)
            {
                // Best-effort reset for development mode only.
            }
        }
    }

    private bool ReadActive()
    {
        try
        {
            if (!File.Exists(_stateFile))
            {
                return false;
            }

            using var document = JsonDocument.Parse(File.ReadAllText(_stateFile));
            return document.RootElement.TryGetProperty("active", out var active) && active.ValueKind == JsonValueKind.True;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private void WriteActive(bool active)
    {
        try
        {
            string? dir = Path.GetDirectoryName(_stateFile);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string json = JsonSerializer.Serialize(new
            {
                active,
                note = "DEVELOPMENT SIMULATION ONLY - not a real Microsoft Store entitlement",
                updatedUtc = DateTimeOffset.UtcNow
            });
            File.WriteAllText(_stateFile, json);
        }
        catch (Exception)
        {
            // Writing failure simply means verification will fail, which is safe.
        }
    }
}
