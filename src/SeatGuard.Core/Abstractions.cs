namespace SeatGuard;

/// <summary>Checks whether a user is licensed. The main entry point for vendors.</summary>
public interface ILicenseGuard
{
    Task<LicenseDecision> CheckAsync(LicenseCheckRequest request, CancellationToken cancellationToken = default);
}

/// <summary>Where usage rights come from (Microsoft Graph in production, a fake in tests).</summary>
public interface IUsageRightsSource
{
    /// <summary>
    /// Returns the user's usage rights for the given plan service identifiers.
    /// Throws <see cref="LicenseSourceUnavailableException"/> for transient failures (throttling, 5xx, network)
    /// and <see cref="LicenseSourceConfigurationException"/> for setup problems (401/403, missing consent).
    /// </summary>
    Task<IReadOnlyList<UsageRight>> GetUsageRightsAsync(
        LicenseCheckRequest request,
        IReadOnlyCollection<string> serviceIdentifiers,
        CancellationToken cancellationToken);
}

/// <summary>Cache for licence lookups. Async so a distributed cache (Redis) can implement it later.</summary>
public interface ILicenseCache
{
    ValueTask<CachedLicense?> GetAsync(string key, CancellationToken cancellationToken);

    /// <param name="key">Cache key.</param>
    /// <param name="value">Lookup result.</param>
    /// <param name="retention">How long to keep the entry (the last-known-good window, not the freshness window).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    ValueTask SetAsync(string key, CachedLicense value, TimeSpan retention, CancellationToken cancellationToken);

    ValueTask RemoveAsync(string key, CancellationToken cancellationToken);
}
