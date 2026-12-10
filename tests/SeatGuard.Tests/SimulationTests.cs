using Microsoft.Extensions.Logging.Abstractions;

namespace SeatGuard.Tests;

public class SimulationTests
{
    private const string GoldUser = "11111111-1111-1111-1111-111111111111";
    private const string OtherUser = "33333333-3333-3333-3333-333333333333";

    private static SimulatedUsageRightsSource CreateSource(Action<SimulationOptions>? configure = null)
    {
        var options = new SimulationOptions { Enabled = true };
        options.Users[GoldUser] = [new SimulatedRight { ServiceIdentifier = TestPlans.Gold }];
        configure?.Invoke(options);
        return new SimulatedUsageRightsSource(options, NullLogger<SimulatedUsageRightsSource>.Instance);
    }

    [Fact]
    public async Task Listed_user_gets_configured_rights()
    {
        var rights = await CreateSource().GetUsageRightsAsync(
            new LicenseCheckRequest(GoldUser), [TestPlans.Basic, TestPlans.Gold], CancellationToken.None);

        var right = Assert.Single(rights);
        Assert.Equal(TestPlans.Gold, right.ServiceIdentifier);
        Assert.Equal(LicenseState.Active, right.State);
    }

    [Fact]
    public async Task User_lookup_is_case_insensitive()
    {
        var rights = await CreateSource().GetUsageRightsAsync(
            new LicenseCheckRequest(GoldUser.ToUpperInvariant()), [TestPlans.Gold], CancellationToken.None);

        Assert.Single(rights);
    }

    [Fact]
    public async Task Unlisted_user_gets_default_rights()
    {
        var source = CreateSource(o => o.Default = [new SimulatedRight { ServiceIdentifier = TestPlans.Basic, State = LicenseState.Suspended }]);

        var rights = await source.GetUsageRightsAsync(
            new LicenseCheckRequest(OtherUser), [TestPlans.Basic, TestPlans.Gold], CancellationToken.None);

        var right = Assert.Single(rights);
        Assert.Equal(LicenseState.Suspended, right.State);
    }

    [Fact]
    public async Task Unlisted_user_with_empty_default_has_no_rights()
    {
        var rights = await CreateSource().GetUsageRightsAsync(
            new LicenseCheckRequest(OtherUser), [TestPlans.Basic, TestPlans.Gold], CancellationToken.None);

        Assert.Empty(rights);
    }

    [Fact]
    public async Task Rights_for_unrequested_plans_are_filtered_out()
    {
        var rights = await CreateSource().GetUsageRightsAsync(
            new LicenseCheckRequest(GoldUser), [TestPlans.Basic], CancellationToken.None);

        Assert.Empty(rights);
    }

    [Fact]
    public async Task Simulated_outage_throws_unavailable()
    {
        var source = CreateSource(o => o.SimulateOutage = true);

        await Assert.ThrowsAsync<LicenseSourceUnavailableException>(() =>
            source.GetUsageRightsAsync(new LicenseCheckRequest(GoldUser), [TestPlans.Gold], CancellationToken.None));
    }

    [Fact]
    public async Task Guard_with_simulation_allows_gold_feature()
    {
        var guard = new LicenseGuard(
            CreateSource(),
            new DictionaryLicenseCache(),
            TestPlans.Options(),
            new ManualTimeProvider(),
            NullLogger<LicenseGuard>.Instance);

        var decision = await guard.CheckAsync(new LicenseCheckRequest(GoldUser, Feature: TestPlans.ExportFeature));

        Assert.True(decision.IsAllowed);
        Assert.Equal(TestPlans.Gold, decision.PlanServiceIdentifier);
    }
}
