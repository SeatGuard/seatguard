using System.Security.Claims;

namespace SeatGuard;

/// <summary>Helpers for reading Entra ID claims.</summary>
public static class SeatGuardClaimsExtensions
{
    private const string ObjectIdClaim = "oid";
    private const string ObjectIdClaimLong = "http://schemas.microsoft.com/identity/claims/objectidentifier";
    private const string TenantIdClaim = "tid";
    private const string TenantIdClaimLong = "http://schemas.microsoft.com/identity/claims/tenantid";

    /// <summary>Entra object ID of the user (<c>oid</c>), or null.</summary>
    public static string? GetEntraObjectId(this ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);
        return principal.FindFirst(ObjectIdClaim)?.Value ?? principal.FindFirst(ObjectIdClaimLong)?.Value;
    }

    /// <summary>Entra tenant ID of the user (<c>tid</c>), or null.</summary>
    public static string? GetEntraTenantId(this ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);
        return principal.FindFirst(TenantIdClaim)?.Value ?? principal.FindFirst(TenantIdClaimLong)?.Value;
    }
}

/// <summary>Convenience methods on <see cref="ILicenseGuard"/>.</summary>
public static class LicenseGuardExtensions
{
    /// <summary>Checks the signed-in user. Use from MCP tools and controllers.</summary>
    public static Task<LicenseDecision> CheckAsync(
        this ILicenseGuard guard,
        ClaimsPrincipal user,
        string? feature = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(guard);
        ArgumentNullException.ThrowIfNull(user);

        var objectId = user.GetEntraObjectId();
        if (string.IsNullOrWhiteSpace(objectId))
        {
            return Task.FromResult(LicenseDecision.Deny(DenialReason.MissingUserIdentity));
        }

        return guard.CheckAsync(new LicenseCheckRequest(objectId, user.GetEntraTenantId(), feature), cancellationToken);
    }

    /// <summary>Checks the signed-in user and throws <see cref="LicenseRequiredException"/> when not licensed.</summary>
    public static async Task EnsureLicensedAsync(
        this ILicenseGuard guard,
        ClaimsPrincipal user,
        string? feature = null,
        CancellationToken cancellationToken = default)
    {
        var decision = await guard.CheckAsync(user, feature, cancellationToken).ConfigureAwait(false);
        if (!decision.IsAllowed)
        {
            throw new LicenseRequiredException(decision);
        }
    }
}

/// <summary>End-user friendly messages for denials. Safe to show in Copilot/Teams (no internal details).</summary>
public static class LicenseMessages
{
    public static string ForUser(LicenseDecision decision)
    {
        ArgumentNullException.ThrowIfNull(decision);

        return decision.Reason switch
        {
            DenialReason.None => "You are licensed.",
            DenialReason.NoLicense => "You don't have a licence for this app. Ask your Microsoft 365 admin to assign you one.",
            DenialReason.LicenseInactive => "Your licence for this app is not active. Ask your Microsoft 365 admin to check the subscription.",
            DenialReason.LicenseSuspended => "Your organisation's subscription for this app is suspended. Ask your Microsoft 365 admin to check billing.",
            DenialReason.FeatureNotInPlan => "This feature isn't included in your plan. Ask your Microsoft 365 admin about upgrading.",
            DenialReason.MissingUserIdentity => "We couldn't identify your account. Please sign in again.",
            DenialReason.LicenseServiceUnavailable => "We couldn't verify your licence right now. Please try again in a few minutes.",
            _ => "You don't have access to this feature.",
        };
    }
}
