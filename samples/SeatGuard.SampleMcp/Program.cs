using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Identity.Web;
using SeatGuard;
using SeatGuard.AspNetCore;
using SeatGuard.Mcp;
using SeatGuard.SampleMcp;

var builder = WebApplication.CreateBuilder(args);

// Entra ID sign-in + token acquisition (SeatGuard calls Graph on behalf of the user).
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddMicrosoftIdentityWebApi(builder.Configuration.GetSection("AzureAd"))
    .EnableTokenAcquisitionToCallDownstreamApi()
    .AddInMemoryTokenCaches();
builder.Services.AddAuthorization();

// SeatGuard core (plans, cache, Graph or simulation).
builder.Services.AddSeatGuard(builder.Configuration.GetSection(SeatGuardOptions.SectionName));

// MCP server + SeatGuard tool filtering.
builder.Services
    .AddMcpServer()
    .WithHttpTransport()
    .WithTools<SampleTools>()
    .WithSeatGuard(builder.Configuration.GetSection(SeatGuardMcpOptions.SectionName));

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();

app.MapMcp("/mcp").RequireAuthorization();

app.Run();
