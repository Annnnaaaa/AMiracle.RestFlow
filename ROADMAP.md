# Roadmap

> **Working rule:** nothing is skipped. Every item here is either done, scheduled, or explicitly deferred with a reason.

What ships today is documented in the [README](README.md); what changed in each release is in the [CHANGELOG](CHANGELOG.md). This file tracks how the project got here and where it goes next.

## Next

- **Reserve the `AMiracle.*` ID prefix on nuget.org** once the first release is out, so look-alike package names cannot be published by others.

## Deferred

Each of these is a deliberate "not yet", with the reason and what would bring it back.

- **Generated streaming operations.** Emitting `StreamEventsAsync` for `text/event-stream` responses needs OpenAPI 3.2's `itemSchema`. The parser reads it already (Microsoft.OpenApi 3.x); the emitter side is the remaining work. *Comes back when* a consumer has a streaming spec to generate from.
- **Automatic SSE reconnection.** Events report `LastEventId` and `ReconnectionInterval`, but a dropped stream is not resumed for you — replaying a `POST` is not always safe, so the caller decides.
- **OAuth flows other than client credentials** (authorization code, device code). Satellite packages will add these as real use cases arrive.
- **Non-JSON body formats** (XML, protobuf). `WithContent(HttpContent)` already sends any body; a pluggable serializer (`IRequestBodySerializer`) waits for demand.
- **Naming-policy-aware field masks.** Expression masks use `[JsonPropertyName]` when present and the C# name otherwise; they do not apply a `JsonNamingPolicy` such as camelCase, because a mask is built before it meets a client's options. Use `[JsonPropertyName]`, `FieldMask<T>.FromPaths(...)` or `FieldsOf` constants until then.
- **Wire values for hand-written enums.** Generated enums carry their API values (`[JsonStringEnumMemberName]` for JSON, `ToWireValue()` for paths, queries and headers). A hand-written enum passed to `WithQuery`, `WithPath` or `WithHeader` is written by its C# name; reading `[JsonStringEnumMemberName]` there needs reflection that is not trim-safe. Pass the wire string until a trim-safe way exists.
- **Cookie parameters in generated clients.** `in: cookie` parameters are ignored; they are rare in APIs meant for server-to-server clients.
- **CLI flags for every config option.** `restflow-gen` takes `--spec`, `--output`, `--namespace`, `--client-name` and `--field-mask-key` inline; `jsonContext`, `nullable`, `tagRenames` and `typeMappings` are config-file only.
- **Real-world spec fixtures.** The generator's fixtures are synthetic and cover each feature in isolation. Large public specs would catch interactions between features. *Comes back when* a consumer's spec exposes a gap.
- **Package icon.** NuGet shows a default icon until an image asset is added to the repository.
- **Public docs site.** The README is the documentation; a site is worth it only once it outgrows one page.
- **Test-framework sample projects** (xUnit, NUnit). The README's testing section shows the harness end to end; separate projects would only repeat it.
- **Source-generated request code** (Refit-style attributes on your own interfaces). The generator produces clients from OpenAPI instead; a second code-generation path would duplicate it.

## Shipped

### Milestone D — Polish & launch

- [x] Target .NET 10 (LTS) — .NET 8 and 9 left support on 10 November 2026
- [x] Header parameters in generated clients; enums sent by their API values in JSON, paths, queries and headers
- [x] `PATCH` bodies default to `application/json` — merge patch is opt-in, since Express, Rails and Django REST Framework do not parse it by default
- [x] XML documentation on every public API, enforced: a missing doc comment fails the build of a shipping project
- [x] `samples/` — two runnable console apps (Quickstart, Production) that need no network
- [x] Benchmarks against RestSharp, Flurl.Http and Refit (`benchmarks/`), results in the README
- [x] AOT smoke test — `tests/AMiracle.RestFlow.AotSmokeTest` is published with `PublishAot=true` and run in CI on Linux and Windows
- [x] CI (GitHub Actions): build + test on Linux and Windows, AOT publish, generator golden-drift check
- [x] Tag-triggered NuGet release through Trusted Publishing — no long-lived API key
- [x] `CHANGELOG.md` (Keep a Changelog)
- [x] `CONTRIBUTING.md`, `CODE_OF_CONDUCT.md`, `SECURITY.md`
- [x] NuGet IDs owned by the `AMiracle` organization from the first publish

### Milestone C — OpenAPI code generator

- [x] `AMiracle.RestFlow.Gen.Core`
    - [x] OpenAPI 3.0 / 3.1 / 3.2 parser on `Microsoft.OpenApi` 3.x, JSON or YAML
    - [x] Nullability read uniformly from the `Null` type flag — a 3.0 `nullable: true` and a 3.1 `type: [T, "null"]` mean the same thing; multi-type schemas downgrade to `JsonElement` with a warning
    - [x] Internal normalized model decoupled from parser types (`ApiModel` / `SchemaModel` / `ServiceModel` / `OperationModel` / `TypeRef`)
    - [x] Direct C# emitters over a small `CodeWriter` — no template language to debug
    - [x] Deterministic, idempotent output (a pure function of spec + config)
    - [x] Non-fatal `ApiModel.Warnings` for parser downgrades
- [x] `restflow-gen` dotnet tool (`AMiracle.RestFlow.Gen`)
    - [x] `--config ./restflow-gen.json`, plus inline flags that override the file
    - [x] Config: `spec`, `output`, `namespace`, `clientName`, `jsonContext`, `fieldMaskKey`, `tagRenames`, `typeMappings`, `nullable`
    - [x] Plain `.cs` output (no `.csproj`): one record per schema, one interface + implementation per tag
    - [x] Per-namespace `JsonSerializerContext` with pinned `TypeInfoPropertyName`s; generated call sites go through it, so AOT publishes are warning-free
    - [x] Schema names that collide with imported types are suffixed, with a warning; acronym runs split properly (`HTTPServer` → `HttpServer`)
    - [x] `oneOf` + discriminator → `JsonPolymorphic` / `JsonDerivedType`; `anyOf` and non-discriminated `oneOf` → `JsonElement` with a warning; `allOf` → single-parent records
    - [x] `required` modifier, `CancellationToken` on every method, `FieldMask<T>` parameters for a `fields`-style query
    - [x] `README.generated.md` breadcrumb with the spec SHA-256 and the regeneration command
- [x] Fixtures: `petstore.json`, `minimal-3.1` and `minimal-3.2`, `operation-shapes.json` (every verb × body × response combination), `colliding-names.json`, and a JSON/YAML `equivalence` pair proving both formats generate identical code
- [x] Verification: generate → Roslyn-compile against `AMiracle.RestFlow` → zero errors; golden-file snapshots of every emitted file (`GOLDEN_UPDATE=1` to refresh)

### Milestone B — Satellite packages

- [x] `PATCH` bodies with a configurable content type (`PatchMediaType`; RFC 7396 merge patch on request); `JsonPatch` documents (RFC 6902) are sent as `application/json-patch+json`
- [x] `JsonPatch` builder — `Add` / `Remove` / `Replace` / `Move` / `Copy` / `Test`
- [x] `FieldMask<T>` — expression and raw-path forms, nested paths, `Exclude`, `UnionWith` / `ExceptWith` / `Union`; three query formatters (`RepeatedKey`, `CommaSeparated`, `BracketArray`); JSON converter for body-embedded masks; `FieldsOf` source generator for the reflection-free path
- [x] Auth: OAuth2 client credentials (coalesced refresh, refresh skew, RFC 6749 §5.2 errors), MSAL / Entra ID, API keys (header or query; static, rotating, caching providers)
- [x] Resilience: `AddRestFlowResilience()` over `Microsoft.Extensions.Http.Resilience`, overridable
- [x] Testing: `FakeHttpMessageHandler` (per-route rules, queued responses, hit counts) and `RequestRecorder`

### Milestone A — Core

- [x] `RestClient` over `HttpClient`, composing with `IHttpClientFactory`
- [x] `ApiRequest` fluent builder (with `Clone()`), convenience verbs, tuple path parameters
- [x] URL encoding of path and query values; single response-body read; `CancellationToken` everywhere
- [x] `ApiResult<T>` non-throwing results; `ApiException`; RFC 7807 `ProblemDetails` and `ValidationProblemDetails`
- [x] `ITokenProvider` + `AuthenticationHandler` with 401-aware refresh
- [x] `IQueryFormatter` + `DefaultQueryFormatter` (OpenAPI `form` / `explode`)
- [x] Source-generated JSON for internal types; `services.AddRestFlow(...)`
- [x] Server-sent events: `StreamEventsAsync`, raw or typed, AOT-safe
