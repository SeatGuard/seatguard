using Microsoft.Extensions.Logging;

namespace SeatGuard;

/// <summary>One fake usage right for the simulated licence source.</summary>
public sealed class SimulatedRight
{
    /// <summary>Plan service identifier (must match a configured plan to count).</summary>
    public string ServiceIdentifier { get; set; } = string.Empty;

    /// <summary>Licence state to report. Default Active.</summary>
    public LicenseState State { get; set; } = LicenseState.Active;
}

/// <summary>
/// Settings for demo/test mode. Bind from "SeatGuard:Simulation".
/// Lets you show every case (licensed, suspended, wrong plan, outage) without a Partner Center offer.
/// Never enable in production.
/// </summary>
public sealed class SimulationOptions
{
    public const string SectionName = "SeatGuard:Simulation";

    /// <summary>When true, SeatGuard reads licences from this configuration instead of Microsoft Graph.</summary>
    public bool Enabled { get; set; }

    /// <summary>When true, every lookup fails as if Microsoft Graph were down (tests the fallback path).</summary>
    public bool SimulateOutage { get; set; }

    /// <summary>Rights for any user not listed in <see cref="Users"/>. Empty = "no licence".</summary>
    public List<SimulatedRight> Default { get; set; } = [];

    /// <summary>Rights per user, keyed by Entra object ID (the <c>oid</c> claim).</summary>
    public Dictionary<string, List<SimulatedRight>> Users { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>Licence source that returns configured fake rights. For demos and tests only.</summary>
public sealed partial class SimulatedUsageRightsSource : IUsageRightsSource
{
    private const string SimulatedCatalogId = "simulated";

    private readonly SimulationOptions _options;

    public SimulatedUsageRightsSource(SimulationOptions options, ILogger<SimulatedUsageRightsSource> logger)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        ArgumentNullException.ThrowIfNull(logger);
        LogSimulationActive(logger);
    }

    public Task<IReadOnlyList<UsageRight>> GetUsageRightsAsync(
        LicenseCheckRequest request,
        IReadOnlyCollection<string> serviceIdentifiers,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(serviceIdentifiers);
        cancellationToken.ThrowIfCancellationRequested();

        if (_options.SimulateOutage)
        {
            throw new LicenseSourceUnavailableException("Simulated outage (SeatGuard:Simulation:SimulateOutage = true).");
        }

        var configured = _options.Users.TryGetValue(request.UserObjectId, out var userRights)
            ? userRights
            : _options.Default;

        IReadOnlyList<UsageRight> rights = configured
            .Where(r => serviceIdentifiers.Count == 0
                        || serviceIdentifiers.Contains(r.ServiceIdentifier, StringComparer.OrdinalIgnoreCase))
            .Select((r, index) => new UsageRight($"simulated-{index}", SimulatedCatalogId, r.ServiceIdentifier, r.State))
            .ToList();

        return Task.FromResult(rights);
    }

    [LoggerMessage(EventId = 1101, Level = LogLevel.Warning,
        Message = "SeatGuard: SIMULATION MODE is on. Licences come from configuration, not Microsoft. Never use this in production.")]
    private static partial void LogSimulationActive(ILogger logger);
}
