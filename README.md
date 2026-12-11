# SeatGuard

A licence "guard" for vendors who sell Microsoft 365 / Copilot agents and MCP servers through Microsoft Marketplace.

Microsoft Marketplace **records** who bought how many licences, but it doesn't **block** unlicensed users.
Your backend has to check. SeatGuard does that check in one line.

[![NuGet](https://img.shields.io/nuget/v/SeatGuard.Mcp?label=SeatGuard.Mcp)](https://www.nuget.org/packages/SeatGuard.Mcp)

**Pricing:** free for small businesses · [commercial licences from $490/yr](#licence) · **Looking for 3 design partners:** [pankilb@outlook.com](mailto:pankilb@outlook.com?subject=SeatGuard%20design%20partner)

## Install

```powershell
dotnet add package SeatGuard.Mcp          # MCP servers (official MCP C# SDK 2.2+)
dotnet add package SeatGuard.AspNetCore   # REST APIs / minimal APIs
```

```csharp
builder.Services.AddSeatGuard(builder.Configuration.GetSection("SeatGuard"));

app.MapGet("/api/reports/export", Export)
   .RequireAuthorization()
   .RequireLicense("reports.export");   // only plans that include this feature
```

## MCP servers: one line hides and blocks tools per plan

```csharp
builder.Services
    .AddMcpServer()
    .WithHttpTransport()
    .WithTools<MyTools>()
    .WithSeatGuard(builder.Configuration.GetSection("SeatGuard:Mcp"));
```

```json
"Mcp": {
  "ToolFeatures": { "<your_tool_name>": "<feature-key>" },
  "PublicTools": [ "get_help" ]
}
```

- **tools/list:** users never see tools their plan doesn't include.
- **tools/call:** even if a client calls it directly, it's refused with a friendly message. Hiding is for user experience; the call check is the security.
- Works with the official MCP C# SDK **2.2.0 or newer**.

## How it decides

1. Reads the user's `oid` / `tid` from their Entra ID token.
2. Checks the cache (licensed: 10 min; not licensed: 1 min, so a new purchase works quickly).
3. Otherwise calls Microsoft Graph `GET /users/{oid}/usageRights?$filter=serviceIdentifier in (...)` on behalf of the user (scope `User.Read`).
4. Picks the highest-ranked **usable** plan (`active`, or `warning` if allowed) and checks the requested feature.
5. If Graph is down: reuses the last good answer for up to 24 h (`UseLastKnownGood`), or denies (`FailClosed`).

Denials return `403` (or `503` when Graph is unreachable) with a message that's safe to show users in Copilot/Teams.
Every failed Graph call is logged with Graph's `request-id` and SeatGuard's `client-request-id`, so Microsoft support can trace it.

## Demo mode (no Partner Center needed)

Show every case to a prospect with real sign-ins and fake licences:

```json
"Simulation": {
  "Enabled": true,
  "SimulateOutage": false,
  "Default": [],
  "Users": {
    "<user-object-id>": [ { "ServiceIdentifier": "demo-basic", "State": "Active" } ]
  }
}
```

Change the plan or `State` (`Active`, `Warning`, `Suspended`, `Inactive`) and restart to demo each case.
`SimulateOutage: true` demos the Graph-down fallback. SeatGuard logs a warning on startup while simulation is on. **Never enable it in production.**

## Solution layout

| Project | Role |
|---|---|
| `SeatGuard.Core` | Pure decision logic and simulation source. No HTTP/Azure dependencies. |
| `SeatGuard.Graph` | Microsoft Graph usageRights adapter (HttpClient, paging, 429/5xx handling, request-id tracing). |
| `SeatGuard.AspNetCore` | DI, memory cache, OBO token provider, `RequireLicense()` filter. |
| `SeatGuard.Mcp` | `WithSeatGuard()` for MCP servers: per-plan tool hiding and call blocking. |
| `samples/SeatGuard.SampleApi` | Minimal API example. |
| `samples/SeatGuard.SampleMcp` | Demo MCP server with placeholder tools: a summary (all plans), a detailed report (higher plans) and free help. |
| `tests/SeatGuard.Tests` | xUnit tests. |

## Build and test

```powershell
dotnet build
dotnet test
```

Or open `SeatGuard.sln` in Visual Studio → Build → Test Explorer → Run All. GitHub Actions runs build, test and pack on every push.

## Use it inside a tool or controller

```csharp
var decision = await guard.CheckAsync(user, "reports.export", ct);
if (!decision.IsAllowed)
{
    return LicenseMessages.ForUser(decision);   // Copilot shows this text to the user
}
```

## Setup checklist (vendor side)

1. **Partner Center:** create a SaaS offer, turn on licence management (Microsoft licence management), create plans.
   Copy each plan's **Service ID** from *Plan overview* into `SeatGuard:Plans:*:ServiceIdentifier`.
2. **App registration (multi-tenant):** add delegated Microsoft Graph `User.Read`; expose your API scope.
   Use a **certificate in Key Vault** as the client credential (see `appsettings.json`), never a secret in config.
3. **Host:** `AddMicrosoftIdentityWebApi(...).EnableTokenAcquisitionToCallDownstreamApi()` + `AddSeatGuard(...)`.
4. **Test:** use demo mode first, then a user with a real licence assigned.

## Who is covered (today)

Work accounts in any customer's Entra tenant, in Microsoft's global cloud, who bought through Microsoft Marketplace.
Not yet: personal Microsoft accounts, non-Microsoft sign-ins (e.g. Claude via your own OAuth), direct-contract customers,
app-only calls, and sovereign clouds. Pluggable licence sources for these are planned for v0.3.

## Known limits (v0.2)

- In-memory cache only: with more than one instance, each one has its own cache (distributed cache planned for v0.3).
- No Partner Center webhook yet, so a cancelled licence takes up to `CacheDuration` to take effect (planned for v0.3).
- usageRights returned **404 on Graph v1.0** in live testing (Dec 2026), so the default is `beta`.
  Microsoft does not support beta in production: re-test v1.0 regularly and switch when it works.
- A 404 from Graph is treated as a **configuration error (HTTP 500)**, never as "no licence".
- Verified end to end against Microsoft Graph usageRights in a dev tenant. First live Partner Center purchase is being validated with design partners; [get in touch](mailto:pankilb@outlook.com?subject=SeatGuard%20design%20partner) if you want to be one.

## Licence

Source-available and dual-licensed: **free for small businesses** under the PolyForm Small Business License 1.0.0,
and a **commercial licence** for larger organisations. See [LICENSING.md](LICENSING.md).
Commercial licences: [Team $490/yr](https://buy.polar.sh/polar_cl_L9FSC9g67mRISPcHZpuptN8zlbeTby11boUTG2NEgcz) · [Business $1,490/yr](https://buy.polar.sh/polar_cl_7RrDodcBgZ31B7wwctXxlZ8zqFxzKc6pABFl93Jfqbg) · [Partner $2,990/yr](https://buy.polar.sh/polar_cl_V4tILE0t3oAgCCiFvsiRDdxqWPkQDcOPZDWLC4JdsAO).
SeatGuard never blocks your production traffic over its own licence.

Security issues: see [SECURITY.md](SECURITY.md). Changes: see [CHANGELOG.md](CHANGELOG.md).
