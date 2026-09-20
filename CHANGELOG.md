# Changelog

All notable changes to AMiracle.RestFlow are documented here.
Format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and the project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- **AOT-safe send surface.** `JsonTypeInfo` overloads for every verb — `PostAsync(body, bodyTypeInfo, responseTypeInfo)`, `PutAsync`, `PatchAsync`, `DeleteAsync`, the generic `SendAsync`, and non-throwing `TryGetAsync` / `TryPostAsync` / `TryPutAsync` / `TryPatchAsync`. Previously only `GetAsync<T>(JsonTypeInfo<T>)` existed, so anything past a GET fell back to reflection.
- **Body-less write verbs.** `PostAsync(ct)` / `PutAsync(ct)` / `PatchAsync(ct)` and their response-returning counterparts, plus `GetAsync(ct)` for responses with no body, `DeleteAsync(body, ct)`, and `SendAsync(method, ct)`.
- **Generator fixture `operation-shapes.json`** covering every (verb × body × response) combination, with goldens and compile tests.

### Fixed

- **Generated clients are now AOT-safe.** With `jsonContext: true` the emitted clients call `{Client}JsonContext.Default.{Type}` instead of the reflection overloads, so publishing with `PublishAot=true` no longer produces IL2026/IL3050 from every generated method. The context pins each entry's `TypeInfoPropertyName` so call sites and registrations cannot drift apart.
- **Generated clients no longer emit wrong or non-compiling code** for body-less `POST`/`PUT`/`PATCH` (which used to serialize the `CancellationToken` as the request body), `DELETE`/`GET` with a body, and unknown verbs.
- **`HEAD` and `OPTIONS` operations** now return `Task<HttpResponseMessage>` instead of awaiting and dropping an undisposed response.
- **An empty `200` with no `Content-Length`** (a chunked empty body) returns `default` instead of throwing `JsonException`. The old guard read `Stream.Length` on a non-seekable network stream, so it never fired against a real server; the `JsonTypeInfo` path had no guard at all.
- **`MsalTokenProvider.InvalidateAsync` is no longer a no-op**: it arms a one-shot force-refresh so the retry after a `401` acquires a new token rather than re-sending the rejected one.
- **CI could not build the solution.** The workflows installed only the .NET 8 SDK, which cannot read a `.slnx`; they now install 9.0.x alongside it, and a `global.json` records the minimum. CI also triggers on `master`, not just `main`.

### Changed

- Generated service files now include `using System.Net.Http;` (needed by `HttpMethod` and `HttpResponseMessage` at the new call sites). Regenerate your clients after upgrading.
- Hand-written `PostAsync(cancellationToken)` / `PutAsync` / `PatchAsync` calls now resolve to the new body-less overloads. They previously bound the token to the `object? body` parameter and sent a serialized `CancellationToken` as the request body; pass `(object?)null` explicitly if you somehow relied on that.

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

[Unreleased]: https://github.com/amiracle/restflow/compare/v0.2.0...HEAD
[0.2.0]: https://github.com/amiracle/restflow/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/amiracle/restflow/releases/tag/v0.1.0
