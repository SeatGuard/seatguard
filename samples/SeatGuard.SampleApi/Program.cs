using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Identity.Web;
using SeatGuard;
using SeatGuard.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// 1. Entra ID sign-in for the API + token acquisition so SeatGuard can call Graph on behalf of the user.
//    The client secret/certificate must come from Key Vault or user-secrets, never appsettings.json.
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddMicrosoftIdentityWebApi(builder.Configuration.GetSection("AzureAd"))
    .EnableTokenAcquisitionToCallDownstreamApi()
    .AddInMemoryTokenCaches();
builder.Services.AddAuthorization();

// 2. SeatGuard: one line.
builder.Services.AddSeatGuard(builder.Configuration.GetSection(SeatGuardOptions.SectionName));

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();

// Any licensed user (any plan).
app.MapGet("/api/leave-balance", () => Results.Ok(new { daysLeft = 12 }))
    .RequireAuthorization()
    .RequireLicense();

// Only plans that include the "reports.export" feature.
app.MapGet("/api/reports/export", () => Results.Ok(new { url = "https://example.invalid/report.csv" }))
    .RequireAuthorization()
    .RequireLicense(Features.ReportsExport);

// Pattern for an MCP tool or controller: check inside the handler.
app.MapGet("/api/whoami/licence", async (HttpContext http, ILicenseGuard guard) =>
{
    var decision = await guard.CheckAsync(http.User, cancellationToken: http.RequestAborted);
    return Results.Ok(new
    {
        decision.IsAllowed,
        Reason = decision.Reason.ToString(),
        Plan = decision.PlanServiceIdentifier,
        decision.IsFromFallback,
        Message = LicenseMessages.ForUser(decision),
    });
}).RequireAuthorization();

app.Run();

internal static class Features
{
    public const string ReportsExport = "reports.export";
}
