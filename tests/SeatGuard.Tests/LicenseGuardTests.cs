using Microsoft.Extensions.Logging.Abstractions;

namespace SeatGuard.Tests;

public class LicenseGuardTests
{
    private const string UserId = "11111111-1111-1111-1111-111111111111";
    private const string TenantId = "22222222-2222-2222-2222-222222222222";

    private readonly FakeUsageRightsSource _source = new();
    private readonly DictionaryLicenseCache _cache = new();
    private readonly ManualTimeProvider _time = new();

    private LicenseGuard CreateGuard(Action<SeatGuardOptions>? configure = null) =>
        new(_source, _cache, TestPlans.Options(configure), _time, NullLogger<LicenseGuard>.Instance);

    private static LicenseCheckRequest Request(string? feature = null) => new(UserId, TenantId, feature);

    [Fact]
    public async Task Missing_object_id_is_denied_without_calling_source()
    {
        var guard = CreateGuard();

        var decision = await guard.CheckAsync(new LicenseCheckRequest(" ", TenantId));

        Assert.Equal(DenialReason.MissingUserIdentity, decision.Reason);
        Assert.Equal(0, _source.Calls);
    }

    [Fact]
    public async Task Second_call_within_cache_duration_uses_cache()
    {
        _source.Rights.Add(TestPlans.Right(TestPlans.Basic, LicenseState.Active));
        var guard = CreateGuard();

        await guard.CheckAsync(Request());
        _time.Advance(TimeSpan.FromMinutes(5));
        var decision = await guard.CheckAsync(Request());

        Assert.True(decision.IsAllowed);
        Assert.Equal(1, _source.Calls);
    }

    [Fact]
    public async Task Expired_positive_entry_is_refreshed()
    {
        _source.Rights.Add(TestPlans.Right(TestPlans.Basic, LicenseState.Active));
        var guard = CreateGuard();

        await guard.CheckAsync(Request());
        _time.Advance(TimeSpan.FromMinutes(11));
        await guard.CheckAsync(Request());

        Assert.Equal(2, _source.Calls);
    }

    [Fact]
    public async Task Negative_result_expires_quickly_so_new_purchase_is_seen()
    {
        var guard = CreateGuard();

        var first = await guard.CheckAsync(Request());
        _source.Rights.Add(TestPlans.Right(TestPlans.Basic, LicenseState.Active));
        _time.Advance(TimeSpan.FromMinutes(2));
        var second = await guard.CheckAsync(Request());

        Assert.False(first.IsAllowed);
        Assert.True(second.IsAllowed);
        Assert.Equal(2, _source.Calls);
    }

    [Fact]
    public async Task Outage_uses_last_known_good_within_max_age()
    {
        _source.Rights.Add(TestPlans.Right(TestPlans.Basic, LicenseState.Active));
        var guard = CreateGuard();

        await guard.CheckAsync(Request());
        _source.Fail = true;
        _time.Advance(TimeSpan.FromHours(2));
        var decision = await guard.CheckAsync(Request());

        Assert.True(decision.IsAllowed);
        Assert.True(decision.IsFromFallback);
    }

    [Fact]
    public async Task Outage_denies_when_last_known_good_is_too_old()
    {
        _source.Rights.Add(TestPlans.Right(TestPlans.Basic, LicenseState.Active));
        var guard = CreateGuard();

        await guard.CheckAsync(Request());
        _source.Fail = true;
        _time.Advance(TimeSpan.FromHours(25));
        var decision = await guard.CheckAsync(Request());

        Assert.Equal(DenialReason.LicenseServiceUnavailable, decision.Reason);
    }

    [Fact]
    public async Task Outage_denies_in_fail_closed_mode()
    {
        _source.Rights.Add(TestPlans.Right(TestPlans.Basic, LicenseState.Active));
        var guard = CreateGuard(o => o.FailureMode = FailureMode.FailClosed);

        await guard.CheckAsync(Request());
        _source.Fail = true;
        _time.Advance(TimeSpan.FromMinutes(11));
        var decision = await guard.CheckAsync(Request());

        Assert.Equal(DenialReason.LicenseServiceUnavailable, decision.Reason);
    }

    [Fact]
    public async Task Outage_with_no_cache_is_denied()
    {
        _source.Fail = true;
        var guard = CreateGuard();

        var decision = await guard.CheckAsync(Request());

        Assert.Equal(DenialReason.LicenseServiceUnavailable, decision.Reason);
    }

    [Fact]
    public async Task Feature_checks_share_one_cached_lookup()
    {
        _source.Rights.Add(TestPlans.Right(TestPlans.Basic, LicenseState.Active));
        var guard = CreateGuard();

        var basic = await guard.CheckAsync(Request("leave.read"));
        var export = await guard.CheckAsync(Request(TestPlans.ExportFeature));

        Assert.True(basic.IsAllowed);
        Assert.Equal(DenialReason.FeatureNotInPlan, export.Reason);
        Assert.Equal(1, _source.Calls);
    }

    [Fact]
    public void Invalid_options_are_rejected()
    {
        Assert.Throws<ArgumentException>(() =>
            new LicenseGuard(_source, _cache, new SeatGuardOptions(), _time, NullLogger<LicenseGuard>.Instance));
    }
}
