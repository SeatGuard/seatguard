namespace SeatGuard.Tests;

public class LicenseEvaluatorTests
{
    [Fact]
    public void No_rights_is_denied_with_NoLicense()
    {
        var decision = LicenseEvaluator.Evaluate([], null, TestPlans.Options());

        Assert.False(decision.IsAllowed);
        Assert.Equal(DenialReason.NoLicense, decision.Reason);
    }

    [Fact]
    public void Active_right_for_configured_plan_is_allowed()
    {
        var rights = new[] { TestPlans.Right(TestPlans.Basic, LicenseState.Active) };

        var decision = LicenseEvaluator.Evaluate(rights, null, TestPlans.Options());

        Assert.True(decision.IsAllowed);
        Assert.Equal(TestPlans.Basic, decision.PlanServiceIdentifier);
    }

    [Fact]
    public void Right_for_unknown_plan_is_ignored()
    {
        var rights = new[] { TestPlans.Right("some-other-offer", LicenseState.Active) };

        var decision = LicenseEvaluator.Evaluate(rights, null, TestPlans.Options());

        Assert.Equal(DenialReason.NoLicense, decision.Reason);
    }

    [Fact]
    public void Plan_id_match_is_case_insensitive()
    {
        var rights = new[] { TestPlans.Right(TestPlans.Basic.ToUpperInvariant(), LicenseState.Active) };

        Assert.True(LicenseEvaluator.Evaluate(rights, null, TestPlans.Options()).IsAllowed);
    }

    [Fact]
    public void Warning_state_is_allowed_by_default()
    {
        var rights = new[] { TestPlans.Right(TestPlans.Basic, LicenseState.Warning) };

        Assert.True(LicenseEvaluator.Evaluate(rights, null, TestPlans.Options()).IsAllowed);
    }

    [Fact]
    public void Warning_state_is_denied_when_configured()
    {
        var rights = new[] { TestPlans.Right(TestPlans.Basic, LicenseState.Warning) };
        var options = TestPlans.Options(o => o.TreatWarningAsActive = false);

        var decision = LicenseEvaluator.Evaluate(rights, null, options);

        Assert.Equal(DenialReason.LicenseInactive, decision.Reason);
    }

    [Theory]
    [InlineData(LicenseState.Suspended, DenialReason.LicenseSuspended)]
    [InlineData(LicenseState.Inactive, DenialReason.LicenseInactive)]
    [InlineData(LicenseState.Unknown, DenialReason.LicenseInactive)]
    public void Unusable_states_are_denied(LicenseState state, DenialReason expected)
    {
        var rights = new[] { TestPlans.Right(TestPlans.Basic, state) };

        Assert.Equal(expected, LicenseEvaluator.Evaluate(rights, null, TestPlans.Options()).Reason);
    }

    [Fact]
    public void Feature_not_in_plan_is_denied()
    {
        var rights = new[] { TestPlans.Right(TestPlans.Basic, LicenseState.Active) };

        var decision = LicenseEvaluator.Evaluate(rights, TestPlans.ExportFeature, TestPlans.Options());

        Assert.Equal(DenialReason.FeatureNotInPlan, decision.Reason);
        Assert.Equal(TestPlans.Basic, decision.PlanServiceIdentifier);
    }

    [Fact]
    public void Feature_in_plan_is_allowed()
    {
        var rights = new[] { TestPlans.Right(TestPlans.Basic, LicenseState.Active) };

        Assert.True(LicenseEvaluator.Evaluate(rights, "LEAVE.READ", TestPlans.Options()).IsAllowed);
    }

    [Fact]
    public void Highest_ranked_usable_plan_wins()
    {
        var rights = new[]
        {
            TestPlans.Right(TestPlans.Basic, LicenseState.Active),
            TestPlans.Right(TestPlans.Gold, LicenseState.Active),
        };

        var decision = LicenseEvaluator.Evaluate(rights, TestPlans.ExportFeature, TestPlans.Options());

        Assert.True(decision.IsAllowed);
        Assert.Equal(TestPlans.Gold, decision.PlanServiceIdentifier);
    }

    [Fact]
    public void Suspended_gold_does_not_hide_active_basic()
    {
        var rights = new[]
        {
            TestPlans.Right(TestPlans.Gold, LicenseState.Suspended),
            TestPlans.Right(TestPlans.Basic, LicenseState.Active),
        };

        var decision = LicenseEvaluator.Evaluate(rights, null, TestPlans.Options());

        Assert.True(decision.IsAllowed);
        Assert.Equal(TestPlans.Basic, decision.PlanServiceIdentifier);
    }
}
