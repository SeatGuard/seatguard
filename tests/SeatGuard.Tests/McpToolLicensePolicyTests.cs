using System.Security.Claims;
using Microsoft.Extensions.Options;
using SeatGuard.Mcp;

namespace SeatGuard.Tests;

public class McpToolLicensePolicyTests
{
    private const string UserId = "11111111-1111-1111-1111-111111111111";
    private const string BasicTool = "get_summary";
    private const string FullTool = "get_detailed_report";
    private const string HelpTool = "get_help";
    private const string UnmappedTool = "get_something_else";

    private readonly RecordingGuard _guard = new();

    private McpToolLicensePolicy CreatePolicy()
    {
        var options = new SeatGuardMcpOptions { PublicTools = [HelpTool] };
        options.ToolFeatures[BasicTool] = "reports.basic";
        options.ToolFeatures[FullTool] = "reports.advanced";
        return new McpToolLicensePolicy(_guard, Options.Create(options));
    }

    private static ClaimsPrincipal User() =>
        new(new ClaimsIdentity([new Claim("oid", UserId)], authenticationType: "test"));

    [Fact]
    public async Task Public_tool_is_allowed_without_user_or_guard_call()
    {
        var decision = await CreatePolicy().CheckToolAsync(user: null, HelpTool);

        Assert.True(decision.IsAllowed);
        Assert.Equal(0, _guard.Calls);
    }

    [Fact]
    public async Task Missing_user_is_denied()
    {
        var decision = await CreatePolicy().CheckToolAsync(user: null, FullTool);

        Assert.Equal(DenialReason.MissingUserIdentity, decision.Reason);
    }

    [Fact]
    public async Task Mapped_tool_checks_its_feature()
    {
        await CreatePolicy().CheckToolAsync(User(), "GET_DETAILED_REPORT");

        Assert.Equal("reports.advanced", _guard.LastFeature);
    }

    [Fact]
    public async Task Unmapped_tool_needs_any_licence()
    {
        await CreatePolicy().CheckToolAsync(User(), UnmappedTool);

        Assert.Equal(1, _guard.Calls);
        Assert.Null(_guard.LastFeature);
    }

    [Fact]
    public async Task Guard_denial_is_returned()
    {
        _guard.Result = LicenseDecision.Deny(DenialReason.FeatureNotInPlan, "basic-plan", LicenseState.Active);

        var decision = await CreatePolicy().CheckToolAsync(User(), FullTool);

        Assert.Equal(DenialReason.FeatureNotInPlan, decision.Reason);
    }

    [Theory]
    [InlineData(DenialReason.None, true, true)]
    [InlineData(DenialReason.LicenseServiceUnavailable, false, true)]
    [InlineData(DenialReason.FeatureNotInPlan, false, false)]
    [InlineData(DenialReason.NoLicense, false, false)]
    public void Tools_stay_listed_only_when_allowed_or_service_down(DenialReason reason, bool allowed, bool expected)
    {
        var decision = new LicenseDecision { IsAllowed = allowed, Reason = reason };

        Assert.Equal(expected, McpToolLicensePolicy.ShouldList(decision));
    }

    private sealed class RecordingGuard : ILicenseGuard
    {
        public LicenseDecision Result { get; set; } = LicenseDecision.Allow("basic-plan", LicenseState.Active);

        public int Calls { get; private set; }

        public string? LastFeature { get; private set; }

        public Task<LicenseDecision> CheckAsync(LicenseCheckRequest request, CancellationToken cancellationToken = default)
        {
            Calls++;
            LastFeature = request.Feature;
            return Task.FromResult(Result);
        }
    }
}
