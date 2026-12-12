# Changelog

All notable changes to AMiracle.RestFlow are documented here.
Format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and the project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.3.0] - 2026-12-12

First public release on nuget.org. Versions 0.1.0 and 0.2.0 below were internal milestones and were never published.

### Added

- **Header parameters in generated clients.** An operation's `in: header` parameters become method parameters and are sent with `WithHeader`; `Accept`, `Content-Type` and `Authorization` header parameters are ignored, as the OpenAPI spec requires. Parameters that camel-case to the same C# name get a location suffix (`statusHeader`, `bodyQuery`) instead of producing code that does not compile.
- **`ApiRequest.WithHeader(name, object?)`** formats numbers, booleans and dates like path and query values, joins collections with commas, and skips `null`.
- **`RestClientOptions.PatchMediaType`** — the content type of a serialized `PATCH` body (see *Changed*).

- **Server-sent events.** `ApiRequest.StreamEventsAsync` reads a `text/event-stream` response as `IAsyncEnumerable<ServerSentEvent<T>>` — raw strings, or typed through a `JsonTypeInfo` (AOT-safe), for `GET` or a body-carrying method such as `POST`. Errors surface as `ApiException` before the first event, a non-event-stream success throws instead of yielding nothing, and abandoning the stream releases the connection. The parser is in-house, so the core package takes no new dependency. Verified against a real socket that `HttpClient.Timeout` and the resilience pipeline's timeouts do not cut long-lived streams.

- **AOT-safe send surface.** `JsonTypeInfo` overloads for every verb — `PostAsync(body, bodyTypeInfo, responseTypeInfo)`, `PutAsync`, `PatchAsync`, `DeleteAsync`, the generic `SendAsync`, and non-throwing `TryGetAsync` / `TryPostAsync` / `TryPutAsync` / `TryPatchAsync`. Previously only `GetAsync<T>(JsonTypeInfo<T>)` existed, so anything past a GET fell back to reflection.
- **Body-less write verbs.** `PostAsync(ct)` / `PutAsync(ct)` / `PatchAsync(ct)` and their response-returning counterparts, plus `GetAsync(ct)` for responses with no body, `DeleteAsync(body, ct)`, and `SendAsync(method, ct)`.
- **Generator fixture `operation-shapes.json`** covering every (verb × body × response) combination, with goldens and compile tests, and `colliding-names.json` for name collisions and acronym runs.
- **`RestClient` conveniences** the README already advertised: `HeadAsync`, `OptionsAsync`, `PatchAsync<T>`, `DeleteAsync<T>`.
- **`FakeHttpMessageHandler.RuleBuilder.HitCount`** so tests can assert per-route call counts. The `Respond*` methods now return the builder for chaining.
- **`AuthenticationHandler.MaxRetryBufferSize`** (default 1 MiB) bounding how much of a request body is buffered to make a 401 retry possible.

### Fixed

- **Generated enums use the API's values on the wire.** They were annotated with `[EnumMember]`, which System.Text.Json ignores, so `in-stock` was written as `InStock` and could not be read back at all. Enums now carry `[JsonStringEnumMemberName]` and the AOT-safe `JsonStringEnumConverter<T>`, and generated services send enum path, query and header values through a generated `ToWireValue()`.
- **Generated methods with a required parameter after an optional one compile.** Required query and header parameters now come first.
- **`JsonPatch` documents are sent as `application/json-patch+json`.** `PatchAsync(patch)` labelled them `application/merge-patch+json` — the RFC 7396 type — so RFC 6902 servers such as ASP.NET Core rejected them, and the documented workaround (`WithHeader("Content-Type", …)`) silently did nothing, because `Content-Type` is a content header. The type is now chosen from the body, on both the reflection and `JsonTypeInfo` paths.
- **`JsonPatch` can set a field to `null`.** `add`, `replace` and `test` now always write a `value` member, as RFC 6902 requires; a `null` value used to be dropped, producing an invalid operation. This holds even under the client's default `WhenWritingNull`.
- **Field masks name the wire field.** `FieldMask<T>.For(x => x.Name)` now uses the property's `[JsonPropertyName]` when present, matching what the `FieldsOf` generator emits. Generated models always carry the attribute, so generated clients' `fields` parameters used to send C# names (`Name`) that case-sensitive APIs ignore.
- **`restflow-gen` inline flags override `--config`.** Passing both used to discard every inline flag.
- **Generated clients are now AOT-safe.** With `jsonContext: true` the emitted clients call `{Client}JsonContext.Default.{Type}` instead of the reflection overloads, so publishing with `PublishAot=true` no longer produces IL2026/IL3050 from every generated method. The context pins each entry's `TypeInfoPropertyName` so call sites and registrations cannot drift apart.
- **Generated clients no longer emit wrong or non-compiling code** for body-less `POST`/`PUT`/`PATCH` (which used to serialize the `CancellationToken` as the request body), `DELETE`/`GET` with a body, and unknown verbs.
- **`HEAD` and `OPTIONS` operations** now return `Task<HttpResponseMessage>` instead of awaiting and dropping an undisposed response.
- **An empty `200` with no `Content-Length`** (a chunked empty body) returns `default` instead of throwing `JsonException`. The old guard read `Stream.Length` on a non-seekable network stream, so it never fired against a real server; the `JsonTypeInfo` path had no guard at all.
- **`MsalTokenProvider.InvalidateAsync` is no longer a no-op**: it arms a one-shot force-refresh so the retry after a `401` acquires a new token rather than re-sending the rejected one.
- **CI could not build the solution.** The workflows installed only the .NET 8 SDK, which cannot read a `.slnx`; they now install the .NET 10 SDK, and a `global.json` records the minimum. CI also triggers on `master`, not just `main`.
- **Token providers are singletons again.** `AddTokenProvider<T>` registered the provider as transient, so `IHttpClientFactory` threw away a caching provider's tokens every time it recycled the handler chain (about every two minutes). Providers are now singletons keyed by logical client, and the container disposes them.
- **Wiring a second client no longer hijacks the first one's credentials.** `AddTokenProvider`, `AddApiKey`, `AddOAuthClientCredentials` and `AddMsalClientCredentials` registered their handler by type, so the last registration won for *every* client. Handlers are now built per client from a factory.
- **`AddRestFlow`'s unkeyed `RestClient` resolves to the first registration**, as documented — `AddTransient` made it the last.
- **A `401` retry now re-sends the request body.** A one-shot body (a `StreamContent` upload) was replayed empty; bodies up to `MaxRetryBufferSize` are buffered first, and larger ones surface the `401` instead of silently sending nothing.
- **A `401` is no longer retried when it cannot help.** If the token after invalidation is the one the server just rejected — bad credentials, or a provider with nothing to invalidate — the `401` is returned rather than costing a second round trip on every call.
- **Short-lived OAuth tokens are cached again.** An `expires_in` at or below `RefreshSkew` (60s by default) put the expiry in the past, sending every request to the token endpoint; the cache window is now at least half the token's lifetime.
- **Validation problems are detected by their root `errors` object**, not by searching the body text — a `detail` string mentioning "errors" was being parsed as a `ValidationProblemDetails`.
- **A failure reading an error body no longer swallows cancellation.**
- **`PathTemplate` actually caches.** The parse cache was only fed by `GetTokenNames`, which nothing but tests called, so `Expand` re-parsed the template on every request.
- **Non-generic `ApiResult.IsSuccess`** carries the `[MemberNotNullWhen]` its generic twin has.
- **Generator name handling.** Acronym runs split correctly (`HTTPServer` → `HttpServer`, was `Httpserver`), and a schema whose name collides with a type the generated files import (`String`, `Task`, `List`, …) is emitted with a `Model` suffix and a warning instead of producing code that cannot compile.
- **Package metadata.** `VersionPrefix` was stale at `0.1.0` in eight projects and missing entirely from `Gen.FieldMask` (which would have shipped as `1.0.0`); it now lives once in `Directory.Build.props`. Repository URLs pointed at a repo that does not exist.
- Dropped the `Scriban` pin — nothing referenced it. Bumped MSAL to 4.90.0 and xunit to 2.9.3.

### Changed

- **Targets .NET 10 (LTS).** .NET 8 and .NET 9 left support on 10 November 2026. Every package targets `net10.0` (the source generator stays on `netstandard2.0`), with `Microsoft.Extensions.*` 10.0.16, `Microsoft.Extensions.Http.Resilience` 10.11.1 and MSAL 4.93.0.
- **`PATCH` bodies are sent as `application/json` by default** (was `application/merge-patch+json`). Express and NestJS leave a merge-patch body unparsed, Rails does not turn it into params, and Django REST Framework rejects it with `415`, while every mainstream client — axios, Python requests, Flurl, RestSharp — sends `application/json`. Set `PatchMediaType = "application/merge-patch+json"` to keep the old behavior. `JsonPatch` documents are unaffected.
- **Releases publish through NuGet Trusted Publishing** — the workflow exchanges a GitHub OIDC token for a one-hour key; there is no stored API key.
- **The `fieldMaskFormat` generator setting is removed.** Nothing read it: the formatter is chosen at runtime through `RestClientOptions.FieldMaskFormatter`. Existing config files that still contain it keep working; the value is ignored as before.
- **XML documentation is enforced** for every public member of the shipping packages; a missing doc comment now fails the build.
- **The README is rewritten as a user guide** covering every option; the milestone history and plans moved to `ROADMAP.md`.
- **Benchmarks run on the host runtime** instead of a pinned .NET 8 job, and compare against current RestSharp (114) and Refit (15).
- **Generator moved to Microsoft.OpenApi 3.10.2** (from 1.6.23; `Microsoft.OpenApi.Readers` replaced by `Microsoft.OpenApi.YamlReader`). Output for existing JSON specs is byte-identical — the golden suite passed unchanged. What it adds:
  - **OpenAPI 3.2** documents are read.
  - **OpenAPI 3.1 YAML** now works. The old 3.1 → 3.0 lowering shim only rewrote JSON, so 1.6 rejected 3.1 YAML outright. 3.0 YAML keeps working as before, now pinned by a test.
  - The shim itself is deleted: 3.1 is read natively, and nullability comes from one place (the `Null` type flag) for every spec version.
  - A discriminator `mapping` value is matched by reference id rather than by suffix, so a bare `dog: Dog` mapping now resolves to its key instead of silently falling back to the schema name.
  - A parameter with no name (an unresolved `$ref`) now fails generation with the operation named, instead of emitting a parameter called `_`.
- Generated service files now include `using System.Net.Http;` (needed by `HttpMethod` and `HttpResponseMessage` at the new call sites). Regenerate your clients after upgrading.
- Hand-written `PostAsync(cancellationToken)` / `PutAsync` / `PatchAsync` calls now resolve to the new body-less overloads. They previously bound the token to the `object? body` parameter and sent a serialized `CancellationToken` as the request body; pass `(object?)null` explicitly if you somehow relied on that.
- Generated type names change where a schema name contains an acronym run or collides with an imported type. Regenerate and expect renames such as `Httpserver` → `HttpServer`.
- `AuthenticationHandler` is no longer resolvable from the container as a service — it is constructed per client. Nothing should have been resolving it directly.
- The `JsonOptions` documentation claimed enums serialize as strings by default; they do not, and the default is unchanged. Generated enums carry `[JsonConverter(typeof(JsonStringEnumConverter))]` on the type, which is the AOT-safe way to get strings; the doc now says how to opt in for hand-written enums. Switching the default would silently change the wire format for every existing consumer.

## [0.2.0]

### Added

- **Resilience.** `AMiracle.RestFlow.Resilience` — standard retry + timeout + circuit-breaker pipeline on top of `Microsoft.Extensions.Http.Resilience`.
- **Auth.** `AMiracle.RestFlow.Auth.OAuth` (client-credentials with caching) and `AMiracle.RestFlow.Auth.Msal` (Azure AD / Entra ID via MSAL).
- **Generator.** OpenAPI 3.1 support via an internal `OpenApi31Shim` that lowers `type: ["string","null"]` to `nullable: true`, strips `$schema`/`$id`, and emits `anyOf` for heterogeneous unions.
- **Field masks.** `AMiracle.RestFlow.Gen.FieldMask` — Roslyn incremental generator that emits `FieldsOf.{Type}` constants for compile-time-safe partial-response selectors. Honors `[JsonPropertyName]`.
- **Testing.** `FakeHttpMessageHandler` with per-route `.When(...).RespondJson(...)` / `.RespondProblem(...)` and a `Recorder` of every request.
- **Samples.** `samples/Quickstart` and `samples/Production` — runnable console apps exercising the fluent API, DI wiring, API key auth, and the resilience pipeline.
- **AOT smoke test.** `tests/AMiracle.RestFlow.AotSmokeTest` — published with `PublishAot=true` in CI to catch trimming/AOT regressions.
- **Benchmarks.** `benchmarks/AMiracle.RestFlow.Benchmarks` — BenchmarkDotNet harness comparing GET + JSON deserialization against RestSharp, Flurl.Http, and Refit over an in-memory handler.
- **Golden-file tests** for the generator with `GOLDEN_UPDATE=1` refresh env var.
- **CI.** GitHub Actions workflows for build/test on Linux + Windows, AOT publish + smoke run, generator-golden drift detection, and tag-triggered NuGet publish.
- XML documentation generation is on for every shippable project.

### Changed

- Internal helpers (`CodeWriter`, `Names`, `OpenApiTypeMap`, `MemberPath`, emitters) are now `internal` rather than `public`; the generator's public surface is `GeneratorRunner`, `GeneratorResult`, `EmittedFile`, and `Diagnostics`.

## [0.1.0]

### Added

- Initial cut of the fluent `RestClient` + `ApiRequest` API.
- `ApiResult<T>` non-throwing result type with RFC 9457 `ProblemDetails`.
- Path/query parameter binding, typed headers, JSON body serialization with source-generation support.
- `FieldMask<T>` + `FieldMaskFormatters` (comma-separated and dotted-path) for partial-response selectors.
- `AMiracle.RestFlow.Auth.ApiKey` — static API key handler.
- `AMiracle.RestFlow.Gen.Core` + `AMiracle.RestFlow.Gen.Cli` — OpenAPI 3.0 → C# client generator emitting typed DTOs, endpoints, and a `JsonSerializerContext`.
- `AddRestFlow(...)` DI extension composing with `IHttpClientFactory`.

[Unreleased]: https://github.com/Annnnaaaa/AMiracle.RestFlow/compare/v0.3.0...HEAD
[0.3.0]: https://github.com/Annnnaaaa/AMiracle.RestFlow/releases/tag/v0.3.0
