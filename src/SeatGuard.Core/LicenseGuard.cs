using Microsoft.Extensions.Logging;

namespace SeatGuard;

/// <summary>
/// Default <see cref="ILicenseGuard"/>: cache first, then the licence source, with an optional
/// last-known-good fallback when the source is down.
/// </summary>
public sealed partial class LicenseGuard : ILicenseGuard
{
    private readonly IUsageRightsSource _source;
    private readonly ILicenseCache _cache;
    private readonly SeatGuardOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<LicenseGuard> _logger;
    private readonly IReadOnlyCollection<string> _serviceIdentifiers;

    public LicenseGuard(
        IUsageRightsSource source,
        ILicenseCache cache,
        SeatGuardOptions options,
        TimeProvider timeProvider,
        ILogger<LicenseGuard> logger)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        var errors = options.Validate();
        if (errors.Count > 0)
        {
            throw new ArgumentException(string.Join(" ", errors), nameof(options));
        }

        _serviceIdentifiers = options.Plans
            .Select(p => p.ServiceIdentifier)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    /// <summary>Builds the cache key for a user. Public so a webhook handler can evict it.</summary>
    public static string CacheKey(string userObjectId, string? tenantId) =>
        $"seatguard:{(tenantId ?? "-").ToLowerInvariant()}:{userObjectId.ToLowerInvariant()}";

    public async Task<LicenseDecision> CheckAsync(LicenseCheckRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.UserObjectId))
        {
            return LicenseDecision.Deny(DenialReason.MissingUserIdentity);
        }

        var key = CacheKey(request.UserObjectId, request.TenantId);
        var now = _timeProvider.GetUtcNow();
        var cached = await _cache.GetAsync(key, cancellationToken).ConfigureAwait(false);

        if (cached is not null && IsFresh(cached, now))
        {
            return LicenseEvaluator.Evaluate(cached.Rights, request.Feature, _options);
        }

        IReadOnlyList<UsageRight> rights;
        try
        {
            rights = await _source.GetUsageRightsAsync(request, _serviceIdentifiers, cancellationToken).ConfigureAwait(false);
        }
        catch (LicenseSourceUnavailableException ex)
        {
            LogSourceUnavailable(_logger, ex, request.TenantId);

            if (_options.FailureMode == FailureMode.UseLastKnownGood
                && cached is not null
                && now - cached.FetchedAt <= _options.LastKnownGoodMaxAge)
            {
                return LicenseEvaluator.Evaluate(cached.Rights, request.Feature, _options, isFromFallback: true);
            }

            return LicenseDecision.Deny(DenialReason.LicenseServiceUnavailable);
        }

        await _cache.SetAsync(key, new CachedLicense(rights, now), _options.LastKnownGoodMaxAge, cancellationToken)
            .ConfigureAwait(false);

        var decision = LicenseEvaluator.Evaluate(rights, request.Feature, _options);
        if (!decision.IsAllowed)
        {
            LogDenied(_logger, request.TenantId, decision.Reason);
        }

        return decision;
    }

    private bool IsFresh(CachedLicense cached, DateTimeOffset now)
    {
        // A "licensed" result is trusted longer than a "not licensed" one, so a fresh purchase is picked up quickly.
        var licensed = LicenseEvaluator.Evaluate(cached.Rights, feature: null, _options).IsAllowed;
        var ttl = licensed ? _options.CacheDuration : _options.NegativeCacheDuration;
        return now - cached.FetchedAt < ttl;
    }

    [LoggerMessage(EventId = 1001, Level = LogLevel.Warning,
        Message = "SeatGuard: licence source unavailable for tenant {TenantId}.")]
    private static partial void LogSourceUnavailable(ILogger logger, Exception exception, string? tenantId);

    [LoggerMessage(EventId = 1002, Level = LogLevel.Information,
        Message = "SeatGuard: denied a user in tenant {TenantId}, reason {Reason}.")]
    private static partial void LogDenied(ILogger logger, string? tenantId, DenialReason reason);
}
