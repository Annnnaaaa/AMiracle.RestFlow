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

A companion library, **AMiracle.RestFlow.Gen**, generates typed SDK clients from OpenAPI 3.0/3.1/3.2 specifications (JSON or YAML) that delegate to this library at runtime.

## Status

**v0.2 — Milestones A, B, and C shipped. Core client + fluent builder; FieldMask (Include/Exclude/Union/Except) with AOT-friendly `FieldsOf<T>` source generator; Auth satellites (ApiKey, OAuth client-credentials, MSAL); resilience integration; testing harness; and an OpenAPI 3.0/3.1/3.2 code generator (parse → normalize → emit) with per-namespace `JsonSerializerContext`, discriminated `oneOf`, golden-file snapshot tests, and a Roslyn compile smoke test. Milestone D (polish, benchmarks, CI, NuGet publish) is next.**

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
| `AMiracle.RestFlow` | Core client, request builder, error model, auth primitives | Milestone A (shipped) |
| `AMiracle.RestFlow.Gen.FieldMask` | Opt-in Roslyn source generator — emits `FieldsOf.{Type}.{Prop}` constants for types marked `[GenerateFieldsOf]` | Milestone B (shipped) |
| `AMiracle.RestFlow.Auth.OAuth` | OAuth2 client-credentials token provider with coalesced refresh | Milestone B (shipped) |
| `AMiracle.RestFlow.Auth.Msal` | Entra/Azure AD token provider (MSAL wrapper) | Milestone B (shipped) |
| `AMiracle.RestFlow.Auth.ApiKey` | Static/rotating/caching API-key provider (header or query) | Milestone B (shipped) |
| `AMiracle.RestFlow.Resilience` | `Microsoft.Extensions.Http.Resilience` integration | Milestone B (shipped) |
| `AMiracle.RestFlow.Testing` | Fake handler + request recorder | Milestone B (shipped) |
| `AMiracle.RestFlow.Gen.Core` | Parse → normalize → emit pipeline (OpenAPI 3.0, 3.1, 3.2; JSON or YAML) | Milestone C (shipped) |
| `AMiracle.RestFlow.Gen.Cli` | `restflow-gen` dotnet tool | Milestone C (shipped) |

## Roadmap

> **Working rule:** nothing is skipped. Every item here is either done, scheduled, or explicitly deferred with a note.

### Milestone A — Core (shipped)

- [x] `RestClient` wrapping `HttpClient`, honoring `IHttpClientFactory`
- [x] `ApiRequest` fluent mutable builder (with `Clone()` for reuse)
- [x] Convenience methods: `GetAsync`, `PostAsync`, `PutAsync`, `PatchAsync`, `DeleteAsync`, `HeadAsync`, `OptionsAsync` — typed + void forms
- [x] Tuple path parameters `(name, value)` for convenience API
- [x] URL encoding of path and query values (`Uri.EscapeDataString`)
- [x] Single response body read (no double-buffering)
- [x] `CancellationToken` on every async operation
- [x] `HttpMethod.Patch` (native in net8) with `application/merge-patch+json` default content type
- [x] `ApiResult<T>` non-throwing result
- [x] RFC 7807 `ProblemDetails` and `ValidationProblemDetails`
- [x] `ApiException` with status, headers, raw body, parsed problem
- [x] `ITokenProvider` + `AuthenticationHandler` (401-aware refresh)
- [x] `IQueryFormatter` + `DefaultQueryFormatter` (OpenAPI `form`/`explode`)
- [x] `JsonSerializerContext` for internal types (AOT-safe)
- [x] `services.AddRestFlow("name", opts)` DI extension
- [x] Unit tests: request building, path template, query formatting, problem-details parsing, error paths

### Milestone B — Satellite packages (shipped)

- [x] **PATCH content type** — default to `application/merge-patch+json` per RFC 7396
- [x] **`JsonPatch` helper** — RFC 6902 operations builder (`Add/Remove/Replace/Move/Copy/Test`)
- [x] **FieldMask**
    - [x] `FieldMask<T>` (Option B — multi-expression, runtime `ExpressionVisitor`)
    - [x] Nested path support (`Customer.Address.City`)
    - [x] Raw string-path variant (`FieldMask<T>.FromPaths(...)`)
    - [x] `IFieldMaskFormatter` with defaults: `CommaSeparated`, `RepeatedKey`, `BracketArray`
    - [x] Symmetric JSON read/write (`FieldMaskJsonConverterFactory` — array-of-strings)
    - [x] Wired into `RestClientOptions` + `ApiRequest.WithFieldMask(...)`
    - [x] `Exclude(expr|path)` plus composition (`UnionWith`, `ExceptWith`, static `Union`)
    - [x] Source generator for `FieldsOf<T>` (Option C — AOT-safe, opt-in via `[GenerateFieldsOf]`, honors `[JsonPropertyName]`)
- [x] **Auth**
    - [x] `AMiracle.RestFlow.Auth.OAuth` — client-credentials with coalesced refresh (single refresh call under concurrent load), refresh skew, `AdditionalParameters`, RFC 6749 §5.2 error shape
    - [x] `AMiracle.RestFlow.Auth.Msal` — wraps `Microsoft.Identity.Client` (confidential client / client-credentials)
    - [x] `AMiracle.RestFlow.Auth.ApiKey` — header or query placement, static / rotating / caching providers (TimeProvider-injectable)
- [x] **Resilience**
    - [x] `AddRestFlowResilience()` builder extension over `Microsoft.Extensions.Http.Resilience`
    - [x] Standard retry/timeout/circuit-breaker defaults, user overrides via configure callback
- [x] **Testing** (`AMiracle.RestFlow.Testing`)
    - [x] `FakeHttpMessageHandler` with per-route (`When(...)`) and sequenced (`EnqueueResponse`) responses
    - [x] `RequestRecorder` with `RecordedRequest` snapshots
    - [ ] XUnit + NUnit samples (deferred to Milestone D)

### Milestone C — OpenAPI code generator (`AMiracle.RestFlow.Gen`) — shipped

- [x] `AMiracle.RestFlow.Gen.Core`
    - [x] OpenAPI 3.0 / 3.1 / 3.2 parser on `Microsoft.OpenApi` 3.x, JSON or YAML (`Microsoft.OpenApi.YamlReader`)
    - [x] Nullability read uniformly from the `Null` type flag — a 3.0 `nullable: true` and a 3.1 `type: [T, "null"]` mean the same thing; multi-type schemas downgrade to `JsonElement` with a warning *(the 1.6-era 3.1 → 3.0 lowering shim is gone)*
    - [x] Internal normalized model decoupled from parser types (`ApiModel` / `SchemaModel` / `ServiceModel` / `OperationModel` / `TypeRef`)
    - [x] Emit pipeline with direct C# emitters + `CodeWriter` *(revised from Scriban — simpler IR-to-text pipeline, no template DSL to debug)*
    - [x] Deterministic output (schemas and tags ordered by ordinal)
    - [x] Idempotent regeneration (pure function of spec + config)
    - [x] Non-fatal `ApiModel.Warnings` surface for parser downgrades
- [x] `AMiracle.RestFlow.Gen.Cli` (`dotnet tool install --global AMiracle.RestFlow.Gen`)
    - [x] `restflow-gen --config ./restflow-gen.json` entry point (plus inline flags)
    - [x] JSON config schema (`spec`, `output`, `namespace`, `clientName`, `jsonContext`, `fieldMaskFormat`, `fieldMaskKey`, `tagRenames`, `typeMappings`, `nullable`)
    - [x] Emits plain `.cs` files (no `.csproj`); user controls compilation
    - [x] Emits one record per schema; one interface + implementation per tag
    - [x] Per-namespace `JsonSerializerContext` (`{ClientName}JsonContext`) — opt-in via `jsonContext: true`; registers every non-enum schema + operation response/body type, each with a pinned `TypeInfoPropertyName`
    - [x] Generated call sites go through that context (`Ctx.Default.Pet`) when it is enabled, so published AOT builds are warning-free; without it they use the reflection overloads
    - [x] Schema names that collide with imported types (`String`, `Task`, …) are suffixed, with a warning; acronym runs split properly (`HTTPServer` → `HttpServer`)
    - [x] Handles `oneOf` with discriminator via `JsonPolymorphic` + `JsonDerivedType`
    - [x] `anyOf` / non-discriminated `oneOf` — downgraded to `System.Text.Json.JsonElement` at reference sites, with a warning; named aliases are not emitted
    - [x] `allOf` base-type composition (single-parent records)
    - [x] `CancellationToken` on every generated method
    - [x] `required` modifier for required schema properties
    - [x] `FieldMask<T>` parameters for operations with a `fields`-style query (opt-in via `fieldMaskKey`)
    - [x] Generates `README.generated.md` breadcrumb with spec SHA-256 + regen command
- [x] Fixtures
    - [x] `petstore.json` — synthetic smoke fixture covering enum / `oneOf`+discriminator / `allOf`-absent / nested refs / dict via `additionalProperties` / `FieldMask` / named and inline anyOf
    - [x] `minimal-3.1.json` — 3.1 fixture exercising `type: [T, "null"]` lowering
    - [x] `operation-shapes.json` — every (verb × body × response) combination, including body-less `POST`/`PUT`/`PATCH`, `DELETE`/`GET` with a body, and `HEAD`/`OPTIONS`
    - [x] `colliding-names.json` — schema names that clash with imported types, plus acronym runs
    - [ ] Customer-specific specs (deferred — land when a real consumer needs them)
- [x] Verification
    - [x] End-to-end test: generate from fixture → Roslyn-compile against `AMiracle.RestFlow` → assert zero errors
    - [x] Golden-file snapshot tests — every emitted file is diffed against committed goldens; re-run with `GOLDEN_UPDATE=1` to refresh after intentional emitter changes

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
- **Automatic SSE reconnection.** Events report `LastEventId` and `ReconnectionInterval`, but a dropped stream is not resumed for you — replaying a `POST` is not always safe, so the caller decides.
- **Generated streaming operations.** Emitting `StreamEventsAsync` for `text/event-stream` responses needs OpenAPI 3.2's `itemSchema`. The parser can now read it (Microsoft.OpenApi 3.x); the emitter side is the remaining work.

## Streaming (server-sent events)

Read a `text/event-stream` response as an `IAsyncEnumerable`, one event at a time, as it arrives:

```csharp
// Typed and AOT-safe: each event's data deserialized through your JsonSerializerContext.
await foreach (var e in client.Request("orders/live").StreamEventsAsync(AppJsonContext.Default.Order, ct))
    Console.WriteLine($"{e.EventType}: {e.Data.Id}");

// POST a body and stream the reply — the shape of most LLM completion APIs.
await foreach (var e in client.Request("v1/completions").StreamEventsAsync(
                   HttpMethod.Post, prompt, AppJsonContext.Default.Prompt, AppJsonContext.Default.Chunk, ct))
    Render(e.Data);

// Raw: for streams that mix payloads or end with a sentinel such as [DONE].
await foreach (var e in client.Request("v1/completions").StreamEventsAsync(HttpMethod.Post, prompt, AppJsonContext.Default.Prompt, ct))
{
    if (e.Data == "[DONE]") break;
    Render(JsonSerializer.Deserialize(e.Data, AppJsonContext.Default.Chunk));
}
```

- It is an ordinary RestFlow request: base address, auth handlers and default headers all apply. `Accept: text/event-stream` is sent unless the request sets its own `Accept`; a client-wide default `Accept` is replaced, not inherited.
- A non-success status throws `ApiException` (with the parsed `ProblemDetails`) before the first event. A success that isn't `text/event-stream` throws `InvalidOperationException` — parsed as SSE, a JSON body would quietly yield nothing.
- `break` or cancellation releases the connection.
- `HttpClient.Timeout` and the `AddRestFlowResilience` timeouts bound only the wait for response headers, not the life of the stream — verified against a real socket in the test suite. Retries likewise cover only getting connected.
- Each event carries `LastEventId` and `ReconnectionInterval` (the stream's latest `id:` and `retry:`) for resuming after a drop; RestFlow does not reconnect on its own.
- No dependency: the parser follows the WHATWG event-stream rules in-house rather than pulling in `System.Net.ServerSentEvents`, which is a separate package on net8.0.

## Field-selection format

The library ships three query-string formatters for sparse-fieldset queries, plus a JSON converter for body-embedded masks:

| Formatter | Output | Use with |
|---|---|---|
| `FieldMaskFormatters.RepeatedKey` **(default)** | `?fields=Id&fields=Customer.Name` | ASP.NET Core defaults, your server |
| `FieldMaskFormatters.CommaSeparated` | `?fields=Id,Customer.Name` (comma URL-encoded) | Google, OData, Stripe, Twilio |
| `FieldMaskFormatters.BracketArray` | `?fields[]=Id&fields[]=Customer.Name` | PHP / Rails ecosystems |
| `FieldMaskJsonConverterFactory` | `"mask": ["Id","Customer.Name"]` inside a JSON body | Body-embedded masks |

Build a mask and attach it to a request:

```csharp
var mask = FieldMask<Order>.For(o => o.Id, o => o.Customer.Name);

var order = await client.Request("api/orders/{id}")
    .WithPath("id", 42)
    .WithFieldMask(mask)
    .GetAsync<Order>();
```

Switch the default formatter or key in one place:

```csharp
services.AddRestFlow("b2bCore", o =>
{
    o.FieldMaskFormatter = FieldMaskFormatters.CommaSeparated;
    o.DefaultFieldMaskKey = "fields";
});
```

## License

[MIT](LICENSE).
