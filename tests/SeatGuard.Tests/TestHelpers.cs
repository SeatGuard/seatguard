using System.Net;
using System.Text;
using SeatGuard.Graph;

namespace SeatGuard.Tests;

internal static class TestPlans
{
    public const string Basic = "basic-plan";
    public const string Gold = "gold-plan";
    public const string ExportFeature = "reports.export";

    public static SeatGuardOptions Options(Action<SeatGuardOptions>? configure = null)
    {
        var options = new SeatGuardOptions
        {
            Plans =
            [
                new PlanDefinition { ServiceIdentifier = Basic, Rank = 1, Features = ["leave.read"] },
                new PlanDefinition { ServiceIdentifier = Gold, Rank = 2, IncludesAllFeatures = true },
            ],
        };
        configure?.Invoke(options);
        return options;
    }

    public static UsageRight Right(string plan, LicenseState state) =>
        new(Guid.NewGuid().ToString(), "catalog-1", plan, state);
}

internal sealed class ManualTimeProvider : TimeProvider
{
    private DateTimeOffset _now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now = _now.Add(by);
}

internal sealed class DictionaryLicenseCache : ILicenseCache
{
    private readonly Dictionary<string, CachedLicense> _items = new(StringComparer.Ordinal);

    public ValueTask<CachedLicense?> GetAsync(string key, CancellationToken cancellationToken) =>
        ValueTask.FromResult(_items.TryGetValue(key, out var value) ? value : null);

    public ValueTask SetAsync(string key, CachedLicense value, TimeSpan retention, CancellationToken cancellationToken)
    {
        _items[key] = value;
        return ValueTask.CompletedTask;
    }

    public ValueTask RemoveAsync(string key, CancellationToken cancellationToken)
    {
        _items.Remove(key);
        return ValueTask.CompletedTask;
    }
}

internal sealed class FakeUsageRightsSource : IUsageRightsSource
{
    public List<UsageRight> Rights { get; } = [];

    public bool Fail { get; set; }

    public int Calls { get; private set; }

    public Task<IReadOnlyList<UsageRight>> GetUsageRightsAsync(
        LicenseCheckRequest request,
        IReadOnlyCollection<string> serviceIdentifiers,
        CancellationToken cancellationToken)
    {
        Calls++;
        if (Fail)
        {
            throw new LicenseSourceUnavailableException("simulated outage");
        }

        return Task.FromResult<IReadOnlyList<UsageRight>>(Rights.ToList());
    }
}

internal sealed class StaticTokenProvider : IGraphAccessTokenProvider
{
    public ValueTask<string> GetAccessTokenAsync(LicenseCheckRequest request, CancellationToken cancellationToken) =>
        ValueTask.FromResult("test-token");
}

internal sealed class QueueHttpHandler : HttpMessageHandler
{
    private readonly Queue<HttpResponseMessage> _responses = new();

    public List<HttpRequestMessage> Requests { get; } = [];

    public void Enqueue(HttpStatusCode status, string json = "{}", Action<HttpResponseMessage>? configure = null)
    {
        var response = new HttpResponseMessage(status)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
        configure?.Invoke(response);
        _responses.Enqueue(response);
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        return Task.FromResult(_responses.Dequeue());
    }
}
