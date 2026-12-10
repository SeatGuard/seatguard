using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;

namespace SeatGuard.Graph;

/// <summary>
/// Reads usage rights from Microsoft Graph: <c>GET /users/{oid}/usageRights?$filter=serviceIdentifier in (...)</c>.
/// Permissions: delegated <c>User.Read</c> (least privileged, own rights) or application <c>User.Read.All</c>.
/// </summary>
public sealed partial class GraphUsageRightsSource : IUsageRightsSource
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;
    private readonly IGraphAccessTokenProvider _tokenProvider;
    private readonly GraphUsageRightsOptions _options;
    private readonly ILogger<GraphUsageRightsSource> _logger;

    public GraphUsageRightsSource(
        HttpClient httpClient,
        IGraphAccessTokenProvider tokenProvider,
        GraphUsageRightsOptions options,
        ILogger<GraphUsageRightsSource> logger)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _tokenProvider = tokenProvider ?? throw new ArgumentNullException(nameof(tokenProvider));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<IReadOnlyList<UsageRight>> GetUsageRightsAsync(
        LicenseCheckRequest request,
        IReadOnlyCollection<string> serviceIdentifiers,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(serviceIdentifiers);

        var token = await _tokenProvider.GetAccessTokenAsync(request, cancellationToken).ConfigureAwait(false);
        var results = new List<UsageRight>();
        string? nextUrl = BuildInitialUrl(request.UserObjectId, serviceIdentifiers);
        var pages = 0;

        while (nextUrl is not null)
        {
            if (++pages > _options.MaxPages)
            {
                LogPageLimitReached(_logger, _options.MaxPages);
                break;
            }

            var page = await GetPageAsync(nextUrl, token, cancellationToken).ConfigureAwait(false);
            if (page is null)
            {
                break;
            }

            foreach (var dto in page.Value ?? Enumerable.Empty<UsageRightDto>())
            {
                results.Add(Map(dto));
            }

            nextUrl = page.NextLink;
        }

        return results;
    }

    internal string BuildInitialUrl(string userObjectId, IReadOnlyCollection<string> serviceIdentifiers)
    {
        var path = $"{_options.ApiVersion.Trim('/')}/users/{Uri.EscapeDataString(userObjectId)}/usageRights";
        if (serviceIdentifiers.Count == 0)
        {
            return path;
        }

        // OData string literals escape a single quote by doubling it.
        var quoted = serviceIdentifiers.Select(id => $"'{id.Replace("'", "''", StringComparison.Ordinal)}'");
        var filter = $"serviceIdentifier in ({string.Join(",", quoted)})";
        return $"{path}?$filter={Uri.EscapeDataString(filter)}";
    }

    private async Task<UsageRightsPage?> GetPageAsync(string url, string token, CancellationToken cancellationToken)
    {
        // client-request-id lets Microsoft support trace this exact call; we log it with Graph's request-id on failure.
        var clientRequestId = Guid.NewGuid().ToString();

        using var message = new HttpRequestMessage(HttpMethod.Get, url);
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        message.Headers.Add(GraphHeaders.ClientRequestId, clientRequestId);
        message.Headers.Add(GraphHeaders.ReturnClientRequestId, "true");

        HttpResponseMessage response;
        try
        {
            response = await _httpClient
                .SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            LogGraphFailure(_logger, 0, null, clientRequestId);
            throw new LicenseSourceUnavailableException(
                $"Microsoft Graph could not be reached ({FormatIds(null, clientRequestId)}).", ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            LogGraphFailure(_logger, 0, null, clientRequestId);
            throw new LicenseSourceUnavailableException(
                $"Microsoft Graph timed out ({FormatIds(null, clientRequestId)}).", ex);
        }

        using (response)
        {
            var status = (int)response.StatusCode;

            if (response.StatusCode == HttpStatusCode.TooManyRequests || status >= 500)
            {
                var requestId = GetRequestId(response);
                LogGraphFailure(_logger, status, requestId, clientRequestId);
                throw new LicenseSourceUnavailableException(
                    $"Microsoft Graph returned {status} ({FormatIds(requestId, clientRequestId)}).",
                    retryAfter: GetRetryAfter(response));
            }

            // 404 is NOT treated as "no rights": the object ID comes from a validated token, so the user exists.
            // A 404 means the endpoint isn't available on this ApiVersion. Swallowing it would deny every paying user.
            if (!response.IsSuccessStatusCode)
            {
                // 400/401/403/404: setup problem (wrong API version, missing permission or consent). Fail loudly.
                var requestId = GetRequestId(response);
                LogGraphFailure(_logger, status, requestId, clientRequestId);
                var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                throw new LicenseSourceConfigurationException(
                    $"Microsoft Graph returned {status} for usageRights ({FormatIds(requestId, clientRequestId)}). " +
                    $"Check API permissions, admin consent and ApiVersion. Body: {Truncate(body, 500)}");
            }

            try
            {
                return await response.Content
                    .ReadFromJsonAsync<UsageRightsPage>(JsonOptions, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (JsonException ex)
            {
                throw new LicenseSourceUnavailableException("Microsoft Graph returned an unreadable response.", ex);
            }
        }
    }

    internal static LicenseState ParseState(string? state) => state?.Trim().ToLowerInvariant() switch
    {
        "active" => LicenseState.Active,
        "warning" => LicenseState.Warning,
        "suspended" => LicenseState.Suspended,
        "inactive" => LicenseState.Inactive,
        _ => LicenseState.Unknown,
    };

    private static UsageRight Map(UsageRightDto dto) => new(
        dto.Id ?? string.Empty,
        dto.CatalogId ?? string.Empty,
        dto.ServiceIdentifier ?? string.Empty,
        ParseState(dto.State));

    private static TimeSpan? GetRetryAfter(HttpResponseMessage response)
    {
        var retryAfter = response.Headers.RetryAfter;
        if (retryAfter?.Delta is { } delta)
        {
            return delta;
        }

        if (retryAfter?.Date is { } date)
        {
            var wait = date - DateTimeOffset.UtcNow;
            return wait > TimeSpan.Zero ? wait : TimeSpan.Zero;
        }

        return null;
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];

    private static string? GetRequestId(HttpResponseMessage response) =>
        response.Headers.TryGetValues(GraphHeaders.RequestId, out var values) ? values.FirstOrDefault() : null;

    internal static string FormatIds(string? requestId, string clientRequestId) =>
        $"request-id: {requestId ?? "n/a"}, client-request-id: {clientRequestId}";

    [LoggerMessage(EventId = 2002, Level = LogLevel.Warning,
        Message = "SeatGuard: Graph usageRights call failed with status {Status}. request-id: {RequestId}, client-request-id: {ClientRequestId}.")]
    private static partial void LogGraphFailure(ILogger logger, int status, string? requestId, string clientRequestId);

    /// <summary>Microsoft Graph tracing header names.</summary>
    internal static class GraphHeaders
    {
        public const string RequestId = "request-id";
        public const string ClientRequestId = "client-request-id";
        public const string ReturnClientRequestId = "return-client-request-id";
    }

    [LoggerMessage(EventId = 2001, Level = LogLevel.Warning,
        Message = "SeatGuard: usageRights paging stopped after {MaxPages} pages.")]
    private static partial void LogPageLimitReached(ILogger logger, int maxPages);

    internal sealed class UsageRightsPage
    {
        [JsonPropertyName("value")]
        public List<UsageRightDto>? Value { get; set; }

        [JsonPropertyName("@odata.nextLink")]
        public string? NextLink { get; set; }
    }

    internal sealed class UsageRightDto
    {
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        [JsonPropertyName("catalogId")]
        public string? CatalogId { get; set; }

        [JsonPropertyName("serviceIdentifier")]
        public string? ServiceIdentifier { get; set; }

        [JsonPropertyName("state")]
        public string? State { get; set; }
    }
}
