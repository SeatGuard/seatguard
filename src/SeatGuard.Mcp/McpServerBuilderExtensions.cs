using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace SeatGuard.Mcp;

/// <summary>Adds SeatGuard licence checks to an MCP server built with the official MCP C# SDK.</summary>
public static class SeatGuardMcpServerBuilderExtensions
{
    /// <summary>
    /// Hides tools the caller's plan doesn't include (tools/list) and blocks them on call (tools/call).
    /// Requires <c>services.AddSeatGuard(...)</c> and an authenticated MCP endpoint.
    /// </summary>
    /// <param name="builder">The MCP server builder.</param>
    /// <param name="configuration">Optional "SeatGuard:Mcp" configuration section.</param>
    public static IMcpServerBuilder WithSeatGuard(this IMcpServerBuilder builder, IConfiguration? configuration = null)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var options = builder.Services.AddOptions<SeatGuardMcpOptions>();
        if (configuration is not null)
        {
            options.Bind(configuration);
        }

        builder.Services.TryAddScoped<McpToolLicensePolicy>();

        return builder.WithRequestFilters(filters =>
        {
            filters.AddListToolsFilter(next => async (context, cancellationToken) =>
            {
                var result = await next(context, cancellationToken).ConfigureAwait(false);

                var services = context.Services;
                if (services is null || result.Tools is null || result.Tools.Count == 0)
                {
                    return result;
                }

                var policy = services.GetRequiredService<McpToolLicensePolicy>();
                if (!policy.HideUnlicensedTools)
                {
                    return result;
                }

                // One licence lookup is cached; each tool is then only a feature check.
                for (var i = result.Tools.Count - 1; i >= 0; i--)
                {
                    var decision = await policy
                        .CheckToolAsync(context.User, result.Tools[i].Name, cancellationToken)
                        .ConfigureAwait(false);
                    if (!McpToolLicensePolicy.ShouldList(decision))
                    {
                        result.Tools.RemoveAt(i);
                    }
                }

                return result;
            });

            filters.AddCallToolFilter(next => async (context, cancellationToken) =>
            {
                var services = context.Services
                    ?? throw new InvalidOperationException("SeatGuard: MCP request has no service provider.");
                var policy = services.GetRequiredService<McpToolLicensePolicy>();

                var decision = await policy
                    .CheckToolAsync(context.User, context.Params?.Name, cancellationToken)
                    .ConfigureAwait(false);

                if (decision.IsAllowed)
                {
                    return await next(context, cancellationToken).ConfigureAwait(false);
                }

                return new CallToolResult
                {
                    Content = [new TextContentBlock { Text = LicenseMessages.ForUser(decision) }],
                    IsError = true,
                };
            });
        });
    }
}
