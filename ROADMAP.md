# SeatGuard roadmap

## Released

- **0.2.0**: Microsoft Marketplace licence checks (Graph usageRights), plan features, caching with outage fallback, `RequireLicense()`, MCP tool filtering (`SeatGuard.Mcp`), demo mode, request-id tracing, NuGet packaging, CI.

## Next: 0.3 "every channel"

1. **Pluggable licence sources**: check your own customer database as well as Microsoft, so direct-contract customers and non-Microsoft sign-ins (for example Claude through your own OAuth server) are covered. A combined source answers "licensed if Microsoft says yes **or** our records say yes".
2. **Data entitlements**: beyond features, limit *which data* a customer may see (for example dataset × year), enforced in the query.
3. **Partner Center SaaS webhook**: clear a tenant's cache the moment a subscription changes; tell MCP clients the tool list changed.
4. **Distributed cache** for multi-instance deployments.
5. **Commercial licence key** check (warning only, never blocks production).

## Later

- App-only (background) checks.
- Node.js / TypeScript port.
- Guest (B2B) user scenarios verified end to end.
