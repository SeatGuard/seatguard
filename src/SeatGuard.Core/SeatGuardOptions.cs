namespace SeatGuard;

/// <summary>One sellable plan of the vendor's offer, as created in Partner Center.</summary>
public sealed class PlanDefinition
{
    /// <summary>The plan's Service ID from Partner Center (Plan overview page). Matches usageRight.serviceIdentifier.</summary>
    public string ServiceIdentifier { get; set; } = string.Empty;

    /// <summary>Friendly name for logs and messages, for example "Gold".</summary>
    public string? DisplayName { get; set; }

    /// <summary>Higher rank wins when a user holds more than one plan.</summary>
    public int Rank { get; set; }

    /// <summary>When true, the plan grants every feature and <see cref="Features"/> is ignored.</summary>
    public bool IncludesAllFeatures { get; set; }

    /// <summary>Feature keys this plan grants, for example "reports.export". Compared case-insensitively.</summary>
    public List<string> Features { get; set; } = [];

    /// <summary>Returns true when this plan grants <paramref name="feature"/>.</summary>
    public bool Grants(string feature) =>
        IncludesAllFeatures || Features.Contains(feature, StringComparer.OrdinalIgnoreCase);
}

/// <summary>SeatGuard configuration. Bind from the "SeatGuard" configuration section.</summary>
public sealed class SeatGuardOptions
{
    public const string SectionName = "SeatGuard";

    /// <summary>The plans of the vendor's offer. At least one is required.</summary>
    public List<PlanDefinition> Plans { get; set; } = [];

    /// <summary>Allow users whose licence is in the Warning (grace) state. Default true.</summary>
    public bool TreatWarningAsActive { get; set; } = true;

    /// <summary>How long a positive (licensed) result is trusted before asking Graph again.</summary>
    public TimeSpan CacheDuration { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>How long a negative (not licensed) result is trusted. Kept short so a new purchase works quickly.</summary>
    public TimeSpan NegativeCacheDuration { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>What to do when Graph is unreachable.</summary>
    public FailureMode FailureMode { get; set; } = FailureMode.UseLastKnownGood;

    /// <summary>Oldest last-known-good result that may be used while Graph is unreachable.</summary>
    public TimeSpan LastKnownGoodMaxAge { get; set; } = TimeSpan.FromHours(24);

    /// <summary>Returns configuration errors; an empty list means the options are valid.</summary>
    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();

        if (Plans.Count == 0)
        {
            errors.Add("SeatGuard: configure at least one plan under SeatGuard:Plans.");
        }

        if (Plans.Any(p => string.IsNullOrWhiteSpace(p.ServiceIdentifier)))
        {
            errors.Add("SeatGuard: every plan needs a ServiceIdentifier (the plan Service ID from Partner Center).");
        }

        var duplicates = Plans
            .Where(p => !string.IsNullOrWhiteSpace(p.ServiceIdentifier))
            .GroupBy(p => p.ServiceIdentifier, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();
        if (duplicates.Count > 0)
        {
            errors.Add($"SeatGuard: duplicate plan ServiceIdentifier(s): {string.Join(", ", duplicates)}.");
        }

        if (CacheDuration <= TimeSpan.Zero || NegativeCacheDuration <= TimeSpan.Zero)
        {
            errors.Add("SeatGuard: CacheDuration and NegativeCacheDuration must be greater than zero.");
        }

        if (LastKnownGoodMaxAge < CacheDuration)
        {
            errors.Add("SeatGuard: LastKnownGoodMaxAge must be at least CacheDuration.");
        }

        return errors;
    }
}
