namespace SeatGuard;

/// <summary>Licence state as reported by Microsoft Graph usageRights.</summary>
public enum LicenseState
{
    /// <summary>A value SeatGuard does not recognise (treated as not usable).</summary>
    Unknown = 0,
    Active,
    /// <summary>Licence is in a grace/warning period (for example a payment problem).</summary>
    Warning,
    Suspended,
    Inactive,
}

/// <summary>Why a request was denied.</summary>
public enum DenialReason
{
    None = 0,
    /// <summary>The user has no licence for any configured plan.</summary>
    NoLicense,
    /// <summary>The user's licence exists but is inactive (or in a state SeatGuard does not accept).</summary>
    LicenseInactive,
    /// <summary>The user's licence is suspended.</summary>
    LicenseSuspended,
    /// <summary>The user is licensed, but no plan they hold includes the requested feature.</summary>
    FeatureNotInPlan,
    /// <summary>The caller's identity (object ID) could not be determined.</summary>
    MissingUserIdentity,
    /// <summary>The licence source could not be reached and no usable last-known-good result exists.</summary>
    LicenseServiceUnavailable,
}

/// <summary>What the guard does when the licence source (Graph) is unreachable.</summary>
public enum FailureMode
{
    /// <summary>Deny the request.</summary>
    FailClosed = 0,
    /// <summary>Reuse the last successful lookup if it is younger than <see cref="SeatGuardOptions.LastKnownGoodMaxAge"/>.</summary>
    UseLastKnownGood,
}

/// <summary>One usage right for one user, as returned by the licence source.</summary>
/// <param name="Id">Usage right ID.</param>
/// <param name="CatalogId">Marketplace catalogue ID of the offer.</param>
/// <param name="ServiceIdentifier">Plan service ID from Partner Center (the "Service ID" on the plan overview).</param>
/// <param name="State">Licence state.</param>
public sealed record UsageRight(string Id, string CatalogId, string ServiceIdentifier, LicenseState State);

/// <summary>A licence check for one user, optionally for one feature.</summary>
/// <param name="UserObjectId">Microsoft Entra object ID (the <c>oid</c> claim) of the calling user.</param>
/// <param name="TenantId">Customer tenant ID (the <c>tid</c> claim). Used for cache partitioning.</param>
/// <param name="Feature">Optional feature key that must be included in the user's plan.</param>
public sealed record LicenseCheckRequest(string UserObjectId, string? TenantId = null, string? Feature = null);

/// <summary>The outcome of a licence check.</summary>
public sealed record LicenseDecision
{
    public required bool IsAllowed { get; init; }

    public DenialReason Reason { get; init; }

    /// <summary>Service identifier of the plan the decision was based on, when there is one.</summary>
    public string? PlanServiceIdentifier { get; init; }

    public LicenseState State { get; init; }

    /// <summary>True when the decision came from the last-known-good cache because the licence source was down.</summary>
    public bool IsFromFallback { get; init; }

    public static LicenseDecision Allow(string planServiceIdentifier, LicenseState state, bool isFromFallback = false) => new()
    {
        IsAllowed = true,
        Reason = DenialReason.None,
        PlanServiceIdentifier = planServiceIdentifier,
        State = state,
        IsFromFallback = isFromFallback,
    };

    public static LicenseDecision Deny(
        DenialReason reason,
        string? planServiceIdentifier = null,
        LicenseState state = LicenseState.Unknown,
        bool isFromFallback = false) => new()
    {
        IsAllowed = false,
        Reason = reason,
        PlanServiceIdentifier = planServiceIdentifier,
        State = state,
        IsFromFallback = isFromFallback,
    };
}

/// <summary>A licence lookup result stored in the cache.</summary>
/// <param name="Rights">Usage rights returned by the source.</param>
/// <param name="FetchedAt">When the source was called.</param>
public sealed record CachedLicense(IReadOnlyList<UsageRight> Rights, DateTimeOffset FetchedAt);
