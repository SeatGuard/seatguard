using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using SeatGuard.Graph;

namespace SeatGuard.Tests;

public sealed class GraphUsageRightsSourceTests : IDisposable
{
    private const string UserId = "11111111-1111-1111-1111-111111111111";

    private readonly QueueHttpHandler _handler = new();

    public void Dispose() => _handler.Dispose();

    private GraphUsageRightsSource CreateSource() => new(
        new HttpClient(_handler) { BaseAddress = new Uri("https://graph.microsoft.com/") },
        new StaticTokenProvider(),
        new GraphUsageRightsOptions(),
        NullLogger<GraphUsageRightsSource>.Instance);

    private static LicenseCheckRequest Request() => new(UserId);

    [Fact]
    public async Task Reads_rights_and_follows_next_link()
    {
        _handler.Enqueue(HttpStatusCode.OK, """
            {
              "@odata.nextLink": "https://graph.microsoft.com/v1.0/users/x/usageRights?$skiptoken=abc",
              "value": [ { "id": "1", "catalogId": "C1", "serviceIdentifier": "basic-plan", "state": "active" } ]
            }
            """);
        _handler.Enqueue(HttpStatusCode.OK, """
            { "value": [ { "id": "2", "catalogId": "C1", "serviceIdentifier": "gold-plan", "state": "Suspended" } ] }
            """);

        var rights = await CreateSource().GetUsageRightsAsync(Request(), ["basic-plan", "gold-plan"], CancellationToken.None);

        Assert.Equal(2, rights.Count);
        Assert.Equal(LicenseState.Active, rights[0].State);
        Assert.Equal(LicenseState.Suspended, rights[1].State);
        Assert.Equal(2, _handler.Requests.Count);
        Assert.Equal("Bearer", _handler.Requests[0].Headers.Authorization?.Scheme);
        Assert.Equal("test-token", _handler.Requests[0].Headers.Authorization?.Parameter);
    }

    [Fact]
    public void Filter_escapes_quotes_and_targets_user()
    {
        var url = CreateSource().BuildInitialUrl(UserId, ["plan'a", "plan-b"]);

        Assert.StartsWith($"{GraphApiVersions.Beta}/users/{UserId}/usageRights?$filter=", url, StringComparison.Ordinal);
        var filter = Uri.UnescapeDataString(url[(url.IndexOf("$filter=", StringComparison.Ordinal) + 8)..]);
        Assert.Equal("serviceIdentifier in ('plan''a','plan-b')", filter);
    }

    [Fact]
    public async Task Throttling_is_reported_as_unavailable_with_retry_after()
    {
        _handler.Enqueue(HttpStatusCode.TooManyRequests, configure: r =>
            r.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(30)));

        var ex = await Assert.ThrowsAsync<LicenseSourceUnavailableException>(() =>
            CreateSource().GetUsageRightsAsync(Request(), ["basic-plan"], CancellationToken.None));

        Assert.Equal(TimeSpan.FromSeconds(30), ex.RetryAfter);
    }

    [Fact]
    public async Task Failures_carry_graph_request_ids_for_support()
    {
        _handler.Enqueue(HttpStatusCode.ServiceUnavailable, configure: r =>
            r.Headers.Add("request-id", "graph-req-123"));

        var ex = await Assert.ThrowsAsync<LicenseSourceUnavailableException>(() =>
            CreateSource().GetUsageRightsAsync(Request(), ["basic-plan"], CancellationToken.None));

        var sent = Assert.Single(_handler.Requests);
        Assert.True(sent.Headers.TryGetValues("client-request-id", out var clientIds));
        var clientRequestId = Assert.Single(clientIds);
        Assert.Contains("request-id: graph-req-123", ex.Message, StringComparison.Ordinal);
        Assert.Contains($"client-request-id: {clientRequestId}", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Server_error_is_reported_as_unavailable()
    {
        _handler.Enqueue(HttpStatusCode.ServiceUnavailable);

        await Assert.ThrowsAsync<LicenseSourceUnavailableException>(() =>
            CreateSource().GetUsageRightsAsync(Request(), ["basic-plan"], CancellationToken.None));
    }

    [Fact]
    public async Task Forbidden_is_reported_as_configuration_problem()
    {
        _handler.Enqueue(HttpStatusCode.Forbidden, """{ "error": { "code": "Authorization_RequestDenied" } }""");

        await Assert.ThrowsAsync<LicenseSourceConfigurationException>(() =>
            CreateSource().GetUsageRightsAsync(Request(), ["basic-plan"], CancellationToken.None));
    }

    [Fact]
    public async Task Not_found_is_a_configuration_problem_not_no_rights()
    {
        // Regression: v1.0 returned 404 in live testing; treating it as "no rights" denied every paying user.
        _handler.Enqueue(HttpStatusCode.NotFound, """{ "error": { "code": "ResourceNotFound" } }""");

        await Assert.ThrowsAsync<LicenseSourceConfigurationException>(() =>
            CreateSource().GetUsageRightsAsync(Request(), ["basic-plan"], CancellationToken.None));
    }

    [Fact]
    public async Task Empty_value_means_no_rights()
    {
        _handler.Enqueue(HttpStatusCode.OK, """{ "value": [] }""");

        var rights = await CreateSource().GetUsageRightsAsync(Request(), ["basic-plan"], CancellationToken.None);

        Assert.Empty(rights);
    }

    [Theory]
    [InlineData("active", LicenseState.Active)]
    [InlineData("WARNING", LicenseState.Warning)]
    [InlineData("inactive", LicenseState.Inactive)]
    [InlineData("unknownFutureValue", LicenseState.Unknown)]
    [InlineData(null, LicenseState.Unknown)]
    public void Parses_states(string? raw, LicenseState expected)
    {
        Assert.Equal(expected, GraphUsageRightsSource.ParseState(raw));
    }
}
