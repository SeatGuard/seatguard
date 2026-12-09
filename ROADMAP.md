# SeatGuard: plan and roadmap

> **SeatGuard** is a working codename. Check trademarks and NuGet availability before publishing.
> Don't put "Copilot" or "Microsoft" in the product name (trademark rules).

## What we are building

A licence-check ("guard") library that Copilot/Teams agent vendors plug into their backend or MCP server.
On every request it answers one question: **"Has this user's company paid for this user, and does their plan include this feature?"**

It reads licence state from Microsoft's **Graph usageRights API**, which Microsoft fills when a customer buys
the vendor's SaaS offer (with licence management turned on) in Microsoft Marketplace.

## Business plan (services first, product second)

| Phase | When | What | Done when |
|---|---|---|---|
| 0. Groundwork | Week 1 | Read your employment contract (IP + moonlighting clauses). Pick final name. Create a personal GitHub repo (not on work laptop accounts). | Contract checked, repo created |
| 1. Library v0.1 | Weeks 1–3 | This repo: Core logic, Graph adapter, ASP.NET Core integration, tests, sample API | Builds green, tests pass, sample runs against a dev tenant |
| 2. Dogfood | Weeks 3–6 | Enrol in Microsoft AI Cloud Partner Program + Microsoft 365 and Copilot program. Publish one small agent of your own with a SaaS offer + licence management, protected by SeatGuard | Your own listing is live; you have hit every Partner Center trap yourself |
| 3. Pre-flight checker | Weeks 6–9 | CLI that scans an MCP endpoint (transport, annotations, RFC 9728 metadata, auth, docs) before Microsoft certification | Checker catches real issues on 3 public MCP servers |
| 4. First customers | Weeks 8–12 | Fixed-price "Copilot launch" service for Indian B2B SaaS vendors; partner with a listing firm (e.g. WeTransact) | 1 paid engagement, 1 case study |
| 5. Productise | Month 4+ | NuGet free tier (1 plan), paid tier (multiple plans, per-tool entitlements, distributed cache, audit export), Node.js port | First paid library licence |

## Library technical roadmap

- **v0.1 (this drop):** usageRights lookup, plan → feature mapping, memory cache, last-known-good fallback, `RequireLicense()` endpoint filter, `EnsureLicensedAsync()` for MCP tools, OBO token provider.
- **v0.2:** Partner Center SaaS fulfillment webhook endpoint → instant cache eviction when a subscription changes.
- **v0.3:** Distributed cache (Redis) implementation of `ILicenseCache`; OpenTelemetry metrics (allow/deny counts per plan).
- **v0.4:** First-class MCP tool filter for `ModelContextProtocol.AspNetCore` (hide tools the user's plan doesn't include).
- **v0.5:** App-only (client credentials) token mode for background jobs; audit log export.

## Architecture (Clean Architecture)

```
SeatGuard.Core          pure decision logic, no Azure/HTTP dependencies (Domain + Application)
SeatGuard.Graph         adapter: Microsoft Graph usageRights over HttpClient (Infrastructure)
SeatGuard.AspNetCore    DI wiring, memory cache, OBO token provider, endpoint filter (Composition)
samples/SampleApi       minimal API showing end-to-end use
tests/SeatGuard.Tests   unit tests for Core + Graph
```

Core depends on nothing but `Microsoft.Extensions.Logging.Abstractions`, so the same decision logic can
later sit behind a different licence source (Stripe, Razorpay, your own database) without a rewrite.
