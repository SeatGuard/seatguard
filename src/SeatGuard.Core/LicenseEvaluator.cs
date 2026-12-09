namespace SeatGuard;

/// <summary>Pure decision logic: usage rights + plans + optional feature → decision. No I/O.</summary>
public static class LicenseEvaluator
{
    public static LicenseDecision Evaluate(
        IReadOnlyList<UsageRight> rights,
        string? feature,
        SeatGuardOptions options,
        bool isFromFallback = false)
    {
        ArgumentNullException.ThrowIfNull(rights);
        ArgumentNullException.ThrowIfNull(options);

        var plansById = options.Plans
            .Where(p => !string.IsNullOrWhiteSpace(p.ServiceIdentifier))
            .ToDictionary(p => p.ServiceIdentifier, StringComparer.OrdinalIgnoreCase);

        // Rights for plans we don't know about (other offers, retired plans) are ignored.
        var matches = new List<PlanMatch>();
        foreach (var right in rights)
        {
            if (plansById.TryGetValue(right.ServiceIdentifier, out var plan))
            {
                matches.Add(new PlanMatch(right, plan));
            }
        }

        if (matches.Count == 0)
        {
            return LicenseDecision.Deny(DenialReason.NoLicense, isFromFallback: isFromFallback);
        }

        var usable = matches
            .Where(m => IsUsable(m.Right.State, options))
            .OrderByDescending(m => m.Plan.Rank)
            .ToList();

        if (usable.Count == 0)
        {
            var suspended = matches.FirstOrDefault(m => m.Right.State == LicenseState.Suspended);
            if (suspended is not null)
            {
                return LicenseDecision.Deny(
                    DenialReason.LicenseSuspended,
                    suspended.Plan.ServiceIdentifier,
                    suspended.Right.State,
                    isFromFallback);
            }

            var first = matches[0];
            return LicenseDecision.Deny(
                DenialReason.LicenseInactive,
                first.Plan.ServiceIdentifier,
                first.Right.State,
                isFromFallback);
        }

        var best = usable[0];
        if (string.IsNullOrWhiteSpace(feature))
        {
            return LicenseDecision.Allow(best.Plan.ServiceIdentifier, best.Right.State, isFromFallback);
        }

        var granting = usable.FirstOrDefault(m => m.Plan.Grants(feature));
        return granting is null
            ? LicenseDecision.Deny(DenialReason.FeatureNotInPlan, best.Plan.ServiceIdentifier, best.Right.State, isFromFallback)
            : LicenseDecision.Allow(granting.Plan.ServiceIdentifier, granting.Right.State, isFromFallback);
    }

    private static bool IsUsable(LicenseState state, SeatGuardOptions options) =>
        state == LicenseState.Active || (state == LicenseState.Warning && options.TreatWarningAsActive);

    private sealed record PlanMatch(UsageRight Right, PlanDefinition Plan);
}
