using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace SeatGuard.AspNetCore;

/// <summary>Minimal-API endpoint filter that blocks unlicensed users.</summary>
public sealed class RequireLicenseFilter : IEndpointFilter
{
    private readonly string? _feature;

    public RequireLicenseFilter(string? feature = null)
    {
        _feature = feature;
    }

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        var httpContext = context.HttpContext;
        if (httpContext.User.Identity?.IsAuthenticated != true)
        {
            return Results.Unauthorized();
        }

        var guard = httpContext.RequestServices.GetRequiredService<ILicenseGuard>();
        var decision = await guard.CheckAsync(httpContext.User, _feature, httpContext.RequestAborted).ConfigureAwait(false);

        if (decision.IsAllowed)
        {
            return await next(context).ConfigureAwait(false);
        }

        var statusCode = decision.Reason == DenialReason.LicenseServiceUnavailable
            ? StatusCodes.Status503ServiceUnavailable
            : StatusCodes.Status403Forbidden;

        return Results.Problem(
            detail: LicenseMessages.ForUser(decision),
            statusCode: statusCode,
            title: "Licence required",
            extensions: new Dictionary<string, object?> { ["reason"] = decision.Reason.ToString() });
    }
}

/// <summary>Adds <c>.RequireLicense()</c> to minimal-API endpoints and route groups.</summary>
public static class RequireLicenseEndpointExtensions
{
    /// <param name="builder">Endpoint or route group builder.</param>
    /// <param name="feature">Optional feature key the user's plan must include.</param>
    public static TBuilder RequireLicense<TBuilder>(this TBuilder builder, string? feature = null)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.AddEndpointFilter(new RequireLicenseFilter(feature));
    }
}
