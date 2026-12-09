namespace SeatGuard.Graph;

/// <summary>Settings for the Graph usageRights adapter. Bind from "SeatGuard:Graph".</summary>
public sealed class GraphUsageRightsOptions
{
    public const string SectionName = "SeatGuard:Graph";

    /// <summary>Graph root. Change only for testing.</summary>
    public Uri BaseAddress { get; set; } = new("https://graph.microsoft.com/");

    /// <summary>
    /// Graph API version. Default "beta": usageRights is documented under beta and returned 404 on v1.0
    /// in live testing (Dec 2026). Microsoft does not support beta for production; switch to "v1.0"
    /// as soon as Microsoft ships usageRights there.
    /// </summary>
    public string ApiVersion { get; set; } = GraphApiVersions.Beta;

    /// <summary>Safety limit on @odata.nextLink pages per lookup.</summary>
    public int MaxPages { get; set; } = 10;

    /// <summary>HTTP timeout for one Graph call.</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(10);
}

/// <summary>Known Microsoft Graph API versions.</summary>
public static class GraphApiVersions
{
    public const string V1 = "v1.0";
    public const string Beta = "beta";
}

/// <summary>Supplies a Graph access token for the user being checked (OBO in web apps, a fake in tests).</summary>
public interface IGraphAccessTokenProvider
{
    ValueTask<string> GetAccessTokenAsync(LicenseCheckRequest request, CancellationToken cancellationToken);
}
