# SeatGuard (working name)

A licence "guard" for vendors who sell Microsoft 365 / Copilot agents and MCP servers through Microsoft Marketplace.

Microsoft Marketplace **records** who bought how many licences, but it doesn't **block** unlicensed users.
Your backend has to check. SeatGuard does that check in one line.

```csharp
builder.Services.AddSeatGuard(builder.Configuration.GetSection("SeatGuard"));

app.MapGet("/api/reports/export", Export)
   .RequireAuthorization()
   .RequireLicense("reports.export");   // only plans that include this feature
```

## How it decides

1. Reads the user's `oid` / `tid` from their Entra ID token.
2. Checks the cache (licensed: 10 min; not licensed: 1 min, so a new purchase works quickly).
3. Otherwise calls Microsoft Graph `GET /users/{oid}/usageRights?$filter=serviceIdentifier in (...)` on behalf of the user (scope `User.Read`).
4. Picks the highest-ranked **usable** plan (`active`, or `warning` if allowed) and checks the requested feature.
5. If Graph is down: reuses the last good answer for up to 24 h (`UseLastKnownGood`), or denies (`FailClosed`).

Denials return `403` (or `503` when Graph is unreachable) with a message that's safe to show users in Copilot/Teams.

## Solution layout

| Project | Role |
|---|---|
| `SeatGuard.Core` | Pure decision logic. No HTTP/Azure dependencies. |
| `SeatGuard.Graph` | Microsoft Graph usageRights adapter (HttpClient, paging, 429/5xx handling). |
| `SeatGuard.AspNetCore` | DI, memory cache, OBO token provider, `RequireLicense()` filter. |
| `samples/SeatGuard.SampleApi` | End-to-end minimal API. |
| `tests/SeatGuard.Tests` | xUnit tests for Core and Graph. |

## Build and test

```powershell
cd C:\Users\Pankil\source\repos\SeatGuard
dotnet build
dotnet test
```

Or open `SeatGuard.sln` in Visual Studio → Build → Test Explorer → Run All.

## Use it inside an MCP tool

```csharp
[McpServerTool(ReadOnly = true), Description("Gets the export report URL.")]
public static async Task<string> ExportReport(
    IHttpContextAccessor http, ILicenseGuard guard, CancellationToken ct)
{
    var decision = await guard.CheckAsync(http.HttpContext!.User, "reports.export", ct);
    if (!decision.IsAllowed)
    {
        return LicenseMessages.ForUser(decision);   // Copilot shows this text to the user
    }

    return "https://.../report.csv";
}
```

## Setup checklist (vendor side)

1. **Partner Center:** create a SaaS offer, turn on licence management (Microsoft licence management), create plans.
   Copy each plan's **Service ID** from *Plan overview* into `SeatGuard:Plans:*:ServiceIdentifier`.
2. **App registration (multi-tenant):** add delegated Microsoft Graph `User.Read`; expose your API scope.
   Use a **certificate in Key Vault** as the client credential (see `appsettings.json`), never a secret in config.
3. **Host:** `AddMicrosoftIdentityWebApi(...).EnableTokenAcquisitionToCallDownstreamApi()` + `AddSeatGuard(...)`.
4. **Test:** call `/api/whoami/licence` in the sample with a user who has / doesn't have a licence assigned.

## Known limits (v0.1)

- In-memory cache only: with more than one instance, each one has its own cache. (Distributed cache is planned for v0.3.)
- No Partner Center webhook yet, so a cancelled licence takes up to `CacheDuration` to take effect. (Planned for v0.2.)
- usageRights returned **404 on Graph v1.0** in live testing (Dec 2026), so the default is `beta`.
  Microsoft does not support beta in production: re-test v1.0 regularly and switch when it works.
- A 404 from Graph is treated as a **configuration error (HTTP 500)**, never as "no licence".
- Not yet tested against a live Partner Center offer. That's the Phase 2 "dogfood" milestone in `ROADMAP.md`.
