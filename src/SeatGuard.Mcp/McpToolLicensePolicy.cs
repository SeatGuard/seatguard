using System.Security.Claims;
using Microsoft.Extensions.Options;

namespace SeatGuard.Mcp;

/// <summary>Which MCP tools need which licence feature. Bind from "SeatGuard:Mcp".</summary>
public sealed class SeatGuardMcpOptions
{
    public const string SectionName = "SeatGuard:Mcp";

    /// <summary>
    /// Tool name → feature key, for example "get_detailed_report" → "reports.advanced".
    /// Tools not listed here need a licence for any plan (unless listed in <see cref="PublicTools"/>).
    /// </summary>
    public Dictionary<string, string> ToolFeatures { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Tools anyone signed in may use without a licence (for example "get_help").</summary>
    public List<string> PublicTools { get; set; } = [];

    /// <summary>
    /// Hide tools the user's plan doesn't include from tools/list. Default true.
    /// Calls are always checked, whatever this is set to: hiding is for user experience, the call check is the security.
    /// </summary>
    public bool HideUnlicensedTools { get; set; } = true;
}

/// <summary>Decides whether a user may see or call an MCP tool. Independent of MCP types so it can be unit-tested.</summary>
public sealed class McpToolLicensePolicy
{
    /// <summary>Plan identifier reported for public tools.</summary>
    public const string PublicToolPlan = "(public)";

    private readonly ILicenseGuard _guard;
    private readonly SeatGuardMcpOptions _options;

    public McpToolLicensePolicy(ILicenseGuard guard, IOptions<SeatGuardMcpOptions> options)
    {
        _guard = guard ?? throw new ArgumentNullException(nameof(guard));
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value;
    }

    public bool HideUnlicensedTools => _options.HideUnlicensedTools;

    public Task<LicenseDecision> CheckToolAsync(ClaimsPrincipal? user, string? toolName, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(toolName) && _options.PublicTools.Contains(toolName, StringComparer.OrdinalIgnoreCase))
        {
            return Task.FromResult(LicenseDecision.Allow(PublicToolPlan, LicenseState.Active));
        }

        if (user is null)
        {
            return Task.FromResult(LicenseDecision.Deny(DenialReason.MissingUserIdentity));
        }

        string? feature = null;
        if (!string.IsNullOrEmpty(toolName))
        {
            _options.ToolFeatures.TryGetValue(toolName, out feature);
        }

        return _guard.CheckAsync(user, feature, cancellationToken);
    }

    /// <summary>
    /// Whether a tool stays in tools/list. During a licence-service outage tools stay visible,
    /// so users get the "try again" message on call rather than tools silently vanishing.
    /// </summary>
    public static bool ShouldList(LicenseDecision decision)
    {
        ArgumentNullException.ThrowIfNull(decision);
        return decision.IsAllowed || decision.Reason == DenialReason.LicenseServiceUnavailable;
    }
}
