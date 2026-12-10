# Changelog

## 0.2.0 (first public release)

### Added
- `SeatGuard.Mcp`: `.WithSeatGuard()` for MCP servers built with the official MCP C# SDK (2.2.0+). Hides tools a user's plan doesn't include from `tools/list` and refuses them on `tools/call`.
- Demo mode (`SeatGuard:Simulation`): fake licences per user, plus outage simulation, for demos and tests without a Partner Center offer.
- Graph tracing: every request sends a `client-request-id`; failures log it together with Graph's `request-id`.
- NuGet packaging with SourceLink and symbol packages; GitHub Actions CI.
- Samples: minimal API and MCP server with placeholder tools.

### Changed
- Microsoft.Identity.Web 4.14.2 (security fixes).

## 0.1.0 (internal)

- Licence checks against Microsoft Graph usageRights (on behalf of the signed-in user).
- Plans with ranked features; positive/negative caching; last-known-good fallback when Graph is down.
- A 404 from Graph is treated as a configuration error, never as "no licence".
- Default Graph API version `beta` (usageRights returned 404 on v1.0 in live testing).
- `RequireLicense()` endpoint filter and `EnsureLicensedAsync()` helper.
