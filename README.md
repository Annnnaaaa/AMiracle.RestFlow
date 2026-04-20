# AMiracle.RestFlow

Fluent, AOT-ready REST client for .NET 8+.

```csharp
// Convenience
var order = await client.GetAsync<Order>("api/orders/{id}", ("id", 42));

// Fluent (full control)
var order = await client
    .Request("api/orders/{id}")
    .WithPath("id", 42)
    .WithQuery("expand", "items")
    .WithHeader("X-Tenant", tenantId)
    .GetAsync<Order>(cancellationToken);
```

A companion library, **AMiracle.RestFlow.Gen**, generates typed SDK clients from OpenAPI 3.0/3.1 specifications that delegate to this library at runtime.

## Status

**v0.1 — Milestone A (in progress).**

See [Roadmap](#roadmap) below for everything that is planned and what is shipped.

## Design principles

- **Small, precise, universal.** One way to call any REST API, without ceremony.
- **AOT- and trim-safe by default.** No reflection on the hot path; source-generated JSON contexts. Reflection-based overloads exist but are attributed `[RequiresDynamicCode]` / `[RequiresUnreferencedCode]`.
- **Dual error model.** Throwing methods (`GetAsync<T>`) for the happy path; non-throwing (`TryGetAsync<T>`) returning `ApiResult<T>` for flow-control-sensitive code.
- **RFC 7807 problem details** as the default error shape, extensible per-client.
- **Auth as middleware.** `ITokenProvider` + `DelegatingHandler`, no opinion on the flow. Satellite packages ship the flows.
- **Composable with `IHttpClientFactory`.** The library does not manage `HttpClient` lifetimes.

## Packages

| Package | Purpose | Status |
|---|---|---|
| `AMiracle.RestFlow` | Core client, request builder, error model, auth primitives | Milestone A |
| `AMiracle.RestFlow.FieldMask.SourceGen` | Opt-in source generator for `FieldsOf<T>` | Milestone B |
| `AMiracle.RestFlow.Auth.OAuth` | OAuth2 client-credentials token provider | Milestone B |
| `AMiracle.RestFlow.Auth.Msal` | Entra/Azure AD token provider (MSAL wrapper) | Milestone B |
| `AMiracle.RestFlow.Auth.ApiKey` | Static/rotating API-key provider | Milestone B |
| `AMiracle.RestFlow.Resilience` | Polly / `Microsoft.Extensions.Http.Resilience` integration | Milestone B |
| `AMiracle.RestFlow.Testing` | Fake handler + request recorder | Milestone B |
| `AMiracle.RestFlow.Gen.Core` | Parse → normalize → emit pipeline | Milestone C |
| `AMiracle.RestFlow.Gen.Cli` | `restflow-gen` dotnet tool | Milestone C |

## Roadmap

> **Working rule:** nothing is skipped. Every item here is either done, scheduled, or explicitly deferred with a note.

### Milestone A — Core (current)

- [ ] `RestClient` wrapping `HttpClient`, honoring `IHttpClientFactory`
- [ ] `ApiRequest` fluent immutable builder
- [ ] Convenience methods: `GetAsync`, `PostAsync`, `PutAsync`, `PatchAsync`, `DeleteAsync`, `HeadAsync`, `OptionsAsync` — typed + void forms
- [ ] Tuple path parameters `(name, value)` for convenience API
- [ ] URL encoding of path and query values (`Uri.EscapeDataString`)
- [ ] Single response body read (no double-buffering)
- [ ] `CancellationToken` on every async operation
- [ ] `HttpMethod.Patch` (native in net8)
- [ ] `ApiResult<T>` non-throwing result
- [ ] RFC 7807 `ProblemDetails` and `ValidationProblemDetails`
- [ ] `ApiException` with status, headers, raw body, parsed problem
- [ ] `ITokenProvider` + `AuthenticationHandler` (401-aware refresh)
- [ ] `IQueryFormatter` + `DefaultQueryFormatter` (OpenAPI `form`/`explode`)
- [ ] `JsonSerializerContext` for internal types (AOT-safe)
- [ ] `services.AddRestFlow("name", opts)` DI extension
- [ ] Unit tests: request building, path template, query formatting, problem-details parsing, error paths

### Milestone B — Satellite packages

- [ ] **FieldMask**
    - [ ] `FieldMask<T>` (Option B — multi-expression, runtime `ExpressionVisitor`)
    - [ ] `IFieldMaskFormatter` with defaults: `CommaSeparated`, `RepeatedKey`, `BracketArray`, `BodyProperty`
    - [ ] Nested path support (`Customer.Name`)
    - [ ] `Exclude(...)` and composition
    - [ ] Symmetric JSON read/write
    - [ ] Source generator for `FieldsOf<T>` (Option C — AOT-safe, opt-in)
- [ ] **Auth**
    - [ ] `AMiracle.RestFlow.Auth.OAuth` — client-credentials, refresh, in-memory cache
    - [ ] `AMiracle.RestFlow.Auth.Msal` — wraps `Microsoft.Identity.Client`
    - [ ] `AMiracle.RestFlow.Auth.ApiKey` — header or query, optional rotation
- [ ] **Resilience**
    - [ ] `AddRestFlowResilience()` builder extension using `Microsoft.Extensions.Http.Resilience`
    - [ ] Standard retry/timeout/circuit-breaker defaults, user overrides
- [ ] **Testing**
    - [ ] `FakeHttpMessageHandler` with per-route and per-sequence responses
    - [ ] `RequestRecorder` for assertion-style tests
    - [ ] XUnit + NUnit samples

### Milestone C — OpenAPI code generator (`AMiracle.RestFlow.Gen`)

- [ ] `AMiracle.RestFlow.Gen.Core`
    - [ ] OpenAPI 3.0 parser (`Microsoft.OpenApi`)
    - [ ] OpenAPI 3.1 parser (supplement where 3.0 parser falls short)
    - [ ] Internal normalized model decoupled from parser types
    - [ ] Emit pipeline with Scriban templates (embedded resources)
    - [ ] Deterministic output (stable ordering for clean git diffs)
    - [ ] Idempotent regeneration
- [ ] `AMiracle.RestFlow.Gen.Cli` (`dotnet tool install --global AMiracle.RestFlow.Gen`)
    - [ ] `restflow-gen --config ./restflow.json` entry point
    - [ ] JSON config schema (spec, output, namespace, tagRenames, typeMappings, nullable, jsonContext, fieldMaskFormat)
    - [ ] Emits plain `.cs` files (no `.csproj`); user controls compilation
    - [ ] Emits one record per schema; one interface + implementation per tag
    - [ ] Per-namespace `JsonSerializerContext`
    - [ ] Handles `oneOf`/`anyOf`/`allOf` via `JsonDerivedType` discriminators
    - [ ] `CancellationToken` on every generated method
    - [ ] `required` modifier for required schema properties
    - [ ] `FieldMask<T>` parameters for operations with a `fields`-style query
    - [ ] Generates `README.generated.md` breadcrumb with spec hash + regen command
- [ ] Fixtures
    - [ ] `b2bCoreApiSpecification.json`
    - [ ] `b2bCoreAdminApiSpecification.json`
    - [ ] Synthetic spec covering `oneOf`/`allOf`/file-upload/deep nesting

### Milestone D — Polish & launch

- [ ] XML doc coverage on all public API (English)
- [ ] Benchmarks vs `RestSharp`, `Flurl.Http`, `Refit` (publish results in README)
- [ ] `AMiracle.RestFlow.AotSmokeTest` project — `dotnet publish -p:PublishAot=true` in CI
- [ ] CI pipeline (GitHub Actions): build, test, pack, AOT publish, generator `git diff --exit-code`
- [ ] NuGet publish workflow (tag-triggered)
- [ ] `CHANGELOG.md` (Keep a Changelog format)
- [ ] `CONTRIBUTING.md` + `CODE_OF_CONDUCT.md`
- [ ] Public docs site (optional — README may suffice for v1)
- [ ] Claim NuGet IDs for every sibling package name before first publish

### Deferred (explicitly)

- **Multi-targeting** (netstandard2.0 / net6.0 / net9.0). Single-target net8.0 for v1; revisit once the public surface is stable and CI has AOT verification on every PR.
- **Source-generated request code** (like `Refit`). Library 2 produces client code from OpenAPI instead; `Refit`-style attributes on user interfaces would duplicate that path.
- **Non-JSON body formats** (XML, protobuf). Expose hooks (`IRequestBodySerializer`) when demand justifies it.
- **OAuth flows other than client-credentials** (authorization code, device code). Satellite packages will add these as real use cases arrive.

## Field-selection format

The library ships four formatters for sparse-fieldset queries:

| Formatter | Output | Use with |
|---|---|---|
| `CommaSeparated(key)` **(default)** | `?fields=Id,Name,Customer.Name` | Google, OData, Stripe, Twilio |
| `RepeatedKey(key)` | `?Fields=Id&Fields=Name` | ASP.NET Core defaults, your server |
| `BracketArray(key)` | `?fields[]=Id&fields[]=Name` | PHP / Rails ecosystems |
| `BodyProperty(name)` | `"Fields": ["Id","Name"]` inside the body | Legacy APIs |

Switch defaults in one line:

```csharp
services.AddRestFlow("b2bCore", o =>
{
    o.FieldMaskFormat = FieldMaskFormat.RepeatedKey("Fields");
});
```

## License

[MIT](LICENSE).
