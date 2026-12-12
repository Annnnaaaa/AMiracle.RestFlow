<div align="center">

# AMiracle.RestFlow

**One small, precise way to call any REST API from .NET.**
Fluent requests · typed results · RFC 7807 errors · pluggable auth · AOT-ready · clients generated from OpenAPI

[![NuGet](https://img.shields.io/nuget/v/AMiracle.RestFlow?logo=nuget&label=NuGet&color=004880)](https://www.nuget.org/packages/AMiracle.RestFlow)
[![Downloads](https://img.shields.io/nuget/dt/AMiracle.RestFlow?label=downloads&color=004880)](https://www.nuget.org/packages/AMiracle.RestFlow)
[![CI](https://img.shields.io/github/actions/workflow/status/Annnnaaaa/AMiracle.RestFlow/ci.yml?branch=master&label=CI&logo=github)](https://github.com/Annnnaaaa/AMiracle.RestFlow/actions/workflows/ci.yml)
[![.NET](https://img.shields.io/badge/.NET-10.0%2B-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![Native AOT](https://img.shields.io/badge/Native%20AOT-ready-2ea44f)](#native-aot-and-trimming)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](https://github.com/Annnnaaaa/AMiracle.RestFlow/blob/master/LICENSE)

</div>

```csharp
// One line for the common case…
var order = await client.GetAsync<Order>("api/orders/{id}", ("id", 42));

// …and a fluent builder when you need full control.
var page = await client
    .Request("api/orders")
    .WithQuery("status", "open")
    .WithQuery("tag", new[] { "rush", "gift" })     // → ?tag=rush&tag=gift
    .WithHeader("X-Tenant", tenantId)
    .WithFieldMask(FieldMask<Order>.For(o => o.Id, o => o.Customer.Name))
    .GetAsync<List<Order>>(cancellationToken);
```

## Why RestFlow

- **No ceremony.** Path templates, query strings, headers and JSON bodies in one readable chain. URL encoding, invariant-culture formatting and content types are handled for you.
- **Errors you can act on.** A failed call throws an `ApiException` with the parsed [RFC 7807](https://www.rfc-editor.org/rfc/rfc7807) problem details, or — if you prefer — returns an `ApiResult<T>` you can branch on without try/catch.
- **Built on `HttpClient`, not around it.** Works with `IHttpClientFactory`, `DelegatingHandler`s and the standard resilience pipeline; RestFlow never owns your connection lifetimes.
- **Auth as middleware.** Bearer tokens, OAuth2 client credentials, Microsoft Entra ID (MSAL) and API keys plug into the handler chain — with token caching, coalesced refresh and a single smart retry on `401`.
- **AOT- and trim-safe.** Every verb has an overload that takes a source-generated `JsonTypeInfo`, the core library has no reflection on its hot path, and a Native AOT publish is verified in CI.
- **Sparse fieldsets and partial updates, typed.** `FieldMask<T>` builds `?fields=` selectors from lambdas; `JsonPatch` builds RFC 6902 documents with the right content type; RFC 7396 merge patch is one setting away.
- **Streaming.** Read `text/event-stream` responses (server-sent events, LLM completions) as an `IAsyncEnumerable`.
- **Generate the client instead of writing it.** `restflow-gen` turns an OpenAPI 3.0 / 3.1 / 3.2 document (JSON or YAML) into typed models and services that run on RestFlow — AOT-safe out of the box.
- **Testable.** A fake handler with per-route responses and a request recorder ship as their own package.

## Contents

- [Packages](#packages)
- [Getting started](#getting-started)
- [Making requests](#making-requests)
- [Responses and errors](#responses-and-errors)
- [Configuration reference](#configuration-reference)
- [Dependency injection](#dependency-injection)
- [Authentication](#authentication)
- [Resilience](#resilience)
- [Field masks (sparse fieldsets)](#field-masks-sparse-fieldsets)
- [Partial updates: merge patch and JSON Patch](#partial-updates-merge-patch-and-json-patch)
- [Streaming: server-sent events](#streaming-server-sent-events)
- [Native AOT and trimming](#native-aot-and-trimming)
- [Generating clients from OpenAPI](#generating-clients-from-openapi)
- [Testing](#testing)
- [Performance](#performance)
- [Requirements](#requirements)
- [Contributing, roadmap and license](#contributing-roadmap-and-license)

## Packages

| Package | What it gives you |
|---|---|
| [`AMiracle.RestFlow`](https://www.nuget.org/packages/AMiracle.RestFlow) | The client: fluent requests, typed results, errors, field masks, JSON Patch, server-sent events, bearer-token auth, DI registration |
| [`AMiracle.RestFlow.Auth.OAuth`](https://www.nuget.org/packages/AMiracle.RestFlow.Auth.OAuth) | OAuth2 client-credentials tokens, cached and refreshed for you |
| [`AMiracle.RestFlow.Auth.Msal`](https://www.nuget.org/packages/AMiracle.RestFlow.Auth.Msal) | Microsoft Entra ID (Azure AD) app tokens through MSAL |
| [`AMiracle.RestFlow.Auth.ApiKey`](https://www.nuget.org/packages/AMiracle.RestFlow.Auth.ApiKey) | API keys in a header or the query string — static, rotating or cached |
| [`AMiracle.RestFlow.Resilience`](https://www.nuget.org/packages/AMiracle.RestFlow.Resilience) | Retries, timeouts and a circuit breaker via `Microsoft.Extensions.Http.Resilience` |
| [`AMiracle.RestFlow.Testing`](https://www.nuget.org/packages/AMiracle.RestFlow.Testing) | `FakeHttpMessageHandler` and `RequestRecorder` for unit tests |
| [`AMiracle.RestFlow.Gen`](https://www.nuget.org/packages/AMiracle.RestFlow.Gen) | `restflow-gen`, the OpenAPI → C# client generator (a dotnet tool) |
| [`AMiracle.RestFlow.Gen.Core`](https://www.nuget.org/packages/AMiracle.RestFlow.Gen.Core) | The generator as a library, to embed it in your own build tooling |
| [`AMiracle.RestFlow.Gen.FieldMask`](https://www.nuget.org/packages/AMiracle.RestFlow.Gen.FieldMask) | Source generator emitting `FieldsOf.{Type}.{Property}` constants for reflection-free field masks |

## Getting started

```bash
dotnet add package AMiracle.RestFlow
```

### Without dependency injection

```csharp
using AMiracle.RestFlow;

var http = new HttpClient { BaseAddress = new Uri("https://api.example.com/") };
var client = new RestClient(http);

var order = await client.GetAsync<Order>("orders/{id}", ("id", 42));
```

### With dependency injection (recommended)

```csharp
using AMiracle.RestFlow.DependencyInjection;

builder.Services.AddRestFlow("orders", o =>
{
    o.BaseAddress = "https://api.example.com/";
    o.DefaultHeaders["User-Agent"] = "my-app/1.0";
});

// Anywhere in your app:
public sealed class OrderService(RestClient client)
{
    public Task<Order?> GetAsync(int id, CancellationToken ct)
        => client.Request("orders/{id}").WithPath("id", id).GetAsync<Order>(ct);
}
```

`AddRestFlow` returns the standard `IHttpClientBuilder`, so everything from `Microsoft.Extensions.Http` — handlers, primary-handler configuration, the resilience pipeline — composes with it.

## Making requests

### Two styles

**Convenience methods** on `RestClient` cover the common one-liners. Path parameters are `(name, value)` tuples:

```csharp
var order   = await client.GetAsync<Order>("orders/{id}", ("id", 42));
var search  = await client.GetAsync<List<Order>>("orders", new { status = "open", page = 2 });
var created = await client.PostAsync<Order>("orders", new CreateOrder("Desk lamp"));
await client.PutAsync("orders/{id}", updated, ("id", 42));
await client.PatchAsync("orders/{id}", new { note = "leave at door" }, ("id", 42));
await client.DeleteAsync("orders/{id}", ("id", 42));
```

**The fluent builder** — `client.Request(pathTemplate)` — gives you every option. Configure, then finish with a verb:

```csharp
var order = await client
    .Request("customers/{customerId}/orders/{orderId}")
    .WithPath("customerId", customerId)
    .WithPath("orderId", orderId)
    .WithQuery("expand", "items")
    .WithHeader("If-None-Match", etag)
    .GetAsync<Order>(cancellationToken);
```

An `ApiRequest` is a small mutable builder: build it, send it, discard it. To reuse a configured request as a template, call `Clone()` and send the copy.

### Path parameters

`{name}` tokens are replaced and URL-encoded with `Uri.EscapeDataString`, so `"a/b c"` becomes `a%2Fb%20c`. Values are formatted with the invariant culture: numbers as `1234.5`, `bool` as `true`/`false`, and `DateTime`, `DateTimeOffset`, `DateOnly` and `TimeOnly` in ISO 8601 round-trip format. A token without a value throws before anything is sent.

```csharp
client.Request("files/{path}/versions/{at}")
      .WithPath("path", "reports/q3 final.pdf")
      .WithPath("at", new DateOnly(2026, 12, 1));
// → files/reports%2Fq3%20final.pdf/versions/2026-12-01

client.Request("a/{x}/b/{y}").WithPath(("x", 1), ("y", 2));   // several at once
```

### Query parameters

```csharp
client.Request("orders")
      .WithQuery("status", "open")              // ?status=open
      .WithQuery("ids", new[] { 1, 2, 3 })      // &ids=1&ids=2&ids=3
      .WithQuery("cursor", null);               // null values are skipped
```

Pass an object to add each of its non-null properties, named by your JSON settings (camelCase by default, or `[JsonPropertyName]`):

```csharp
client.Request("orders").WithQuery(new { Status = "open", PageSize = 50 });   // ?status=open&pageSize=50
```

Enums in paths, queries and headers are written by their C# name. When an API uses different values (`in-stock` for `InStock`), pass the wire string — clients generated by `restflow-gen` do this for you through `ToWireValue()`.

The default formatter follows the OpenAPI `form` style with `explode=true` (collections become repeated keys). Replace it with your own `IQueryFormatter` through [`RestClientOptions.QueryFormatter`](#configuration-reference).

### Headers

```csharp
client.Request("orders").WithHeader("X-Request-Id", requestId);
```

Non-string values are formatted like path and query values, collections are joined with commas, and `null` adds nothing:

```csharp
client.Request("orders")
      .WithHeader("X-Page-Size", 50)                    // X-Page-Size: 50
      .WithHeader("X-Since", DateTimeOffset.UtcNow)     // ISO 8601
      .WithHeader("X-Tags", new[] { "a", "b" });        // X-Tags: a,b
```

Per-request headers override same-named [`DefaultHeaders`](#configuration-reference). Headers are set on the request message, never on the shared `HttpClient`, so they are safe with `IHttpClientFactory`.

### Request bodies

Objects passed as a body are serialized to JSON with [`JsonOptions`](#configuration-reference) and sent as UTF-8:

| Body | Content type sent |
|---|---|
| any object, with `POST` / `PUT` / `DELETE` / custom methods | `application/json` |
| any object, with `PATCH` | [`PatchMediaType`](#configuration-reference) — `application/json` by default, or e.g. `application/merge-patch+json` ([RFC 7396](https://www.rfc-editor.org/rfc/rfc7396)) |
| a `JsonPatch` document, with any method | `application/json-patch+json` ([RFC 6902](https://www.rfc-editor.org/rfc/rfc6902)) |
| `WithContent(httpContent)` | whatever the `HttpContent` declares — form data, multipart, a stream, XML… |

```csharp
// Multipart upload — any HttpContent works and takes precedence over a serialized body.
using var form = new MultipartFormDataContent { { new StreamContent(file), "file", "report.pdf" } };
await client.Request("uploads").WithContent(form).PostAsync(cancellationToken);
```

### Every verb

On an `ApiRequest`:

| Verb | Without a response body | With a typed response |
|---|---|---|
| `GET` | `GetAsync()` | `GetAsync<T>()` |
| `POST` | `PostAsync()` · `PostAsync(body)` | `PostAsync<T>()` · `PostAsync<T>(body)` |
| `PUT` | `PutAsync()` · `PutAsync(body)` | `PutAsync<T>()` · `PutAsync<T>(body)` |
| `PATCH` | `PatchAsync()` · `PatchAsync(body)` | `PatchAsync<T>()` · `PatchAsync<T>(body)` |
| `DELETE` | `DeleteAsync()` · `DeleteAsync(body)` | `DeleteAsync<T>()` · `DeleteAsync<T>(body)` |
| `HEAD` / `OPTIONS` | `HeadAsync()` / `OptionsAsync()` return the raw `HttpResponseMessage` — dispose it | |
| anything else | `SendAsync(method)` · `SendAsync(method, body)` | `SendAsync<T>(method, body)` |

Every method takes an optional `CancellationToken`. Methods that serialize or deserialize JSON also come in [AOT-safe forms](#native-aot-and-trimming) that take a `JsonTypeInfo`. `RestClient` also exposes `SendAsync`, `TrySendAsync` and `SendRawAsync` for an `HttpRequestMessage` you built yourself.

## Responses and errors

### Success

A typed call deserializes the body with [`JsonOptions`](#configuration-reference) straight from the response stream — the body is read once, never buffered twice. A `204 No Content`, a `Content-Length: 0`, or a chunked body that turns out to be empty returns `default` instead of throwing.

### Failure, the throwing way

Any non-2xx status throws `ApiException`:

```csharp
try
{
    await client.PostAsync<Order>("orders", draft);
}
catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
{
    logger.LogWarning("Order conflict: {Detail}", ex.Problem?.Detail);
}
```

| `ApiException` member | Contents |
|---|---|
| `StatusCode`, `ReasonPhrase` | The response status |
| `Problem` | The parsed problem details — always populated (see below) |
| `RawBody` | The response body as text, for logging |
| `ResponseHeaders` | The response headers (`Retry-After`, `WWW-Authenticate`, …) |
| `RequestMethod`, `RequestUri` | What was being called |
| `Message` | `Problem.Detail`, else `Problem.Title`, else the reason phrase |

### Failure, the non-throwing way

`Try*` methods return an `ApiResult<T>` (or `ApiResult` for no body) instead of throwing on an HTTP error:

```csharp
var result = await client.Request("orders/{id}").WithPath("id", id).TryGetAsync<Order>(ct);

if (result.IsSuccess)
    return result.Value;

if (result.StatusCode == HttpStatusCode.NotFound)
    return null;

throw new InvalidOperationException(result.Problem.Title);   // Problem is non-null when !IsSuccess
```

`ApiResult<T>` carries `IsSuccess`, `StatusCode`, `Headers`, `Value`, `Problem` and `RawBody`. Available as `TryGetAsync`, `TryPostAsync`, `TryPutAsync`, `TryPatchAsync`, `TryDeleteAsync` on the builder and `TrySendAsync` on the client. Network failures and cancellation still throw — only HTTP error statuses become results.

### Problem details

Error bodies are parsed as [RFC 7807](https://www.rfc-editor.org/rfc/rfc7807) problem details whatever the server sends:

- a JSON object with a root `errors` member → `ValidationProblemDetails` (the ASP.NET Core validation shape), with `Errors` as field → messages;
- any other JSON object → `ProblemDetails`, with unknown members in `Extensions`;
- plain text, HTML or malformed JSON → a `ProblemDetails` whose `Detail` is the body text;
- an empty body → a `ProblemDetails` with the status code and reason phrase.

`Status` and `Title` are always filled in, from the response if the body doesn't say.

```csharp
catch (ApiException ex) when (ex.Problem is ValidationProblemDetails v)
{
    foreach (var (field, messages) in v.Errors)
        ModelState.AddModelError(field, string.Join(" ", messages));
}
```

## Configuration reference

Everything a `RestClient` can be configured with lives on `RestClientOptions` — pass it to the constructor, or set it in `AddRestFlow`:

| Option | Default | What it does |
|---|---|---|
| `BaseAddress` | `null` | Base URI for relative paths. Applied to the `HttpClient` only if it has none of its own. |
| `JsonOptions` | `JsonSerializerDefaults.Web` + `WhenWritingNull` | Serializes bodies and deserializes typed responses: camelCase names, case-insensitive reads, `null` properties omitted. |
| `DefaultHeaders` | empty | Headers added to every request; a per-request `WithHeader` of the same name wins. |
| `PatchMediaType` | `"application/json"` | Content type of a serialized `PATCH` body. See [partial updates](#partial-updates-merge-patch-and-json-patch). |
| `QueryFormatter` | `DefaultQueryFormatter.Instance` | Turns query parameters into a query string (`form`, `explode=true`). |
| `FieldMaskFormatter` | `FieldMaskFormatters.RepeatedKey` | How `WithFieldMask` writes a mask — see [field masks](#field-masks-sparse-fieldsets). |
| `DefaultFieldMaskKey` | `"fields"` | Query key used by `WithFieldMask` when none is passed. |

```csharp
var options = new RestClientOptions
{
    BaseAddress = "https://api.example.com/v2/",
    FieldMaskFormatter = FieldMaskFormatters.CommaSeparated,
    DefaultFieldMaskKey = "select",
};
options.DefaultHeaders["Accept-Language"] = "en";
options.JsonOptions.Converters.Add(new JsonStringEnumConverter<OrderStatus>());

var client = new RestClient(httpClient, options);
```

> **Enums** are written as numbers by default, which keeps the defaults AOT-friendly. Opt in to strings per enum with `[JsonConverter(typeof(JsonStringEnumConverter))]` on the type (generated enums already do this), or for every use of an enum with `JsonStringEnumConverter<TEnum>` as above.

## Dependency injection

```csharp
services.AddRestFlow(name, configure)   // → IHttpClientBuilder
```

registers a named `HttpClient` through `IHttpClientFactory` and a `RestClient` on top of it:

- **One API:** inject `RestClient` directly. When several clients are registered, the unkeyed `RestClient` is the **first** one.
- **Several APIs:** each is also a [keyed service](https://learn.microsoft.com/dotnet/core/extensions/dependency-injection#keyed-services) under its name.

```csharp
services.AddRestFlow("billing",  o => o.BaseAddress = "https://billing.example.com/")
        .AddOAuthClientCredentials(o => { /* … */ });

services.AddRestFlow("catalog",  o => o.BaseAddress = "https://catalog.example.com/")
        .AddApiKey(configuration["Catalog:ApiKey"]!);

public sealed class Checkout(
    [FromKeyedServices("billing")] RestClient billing,
    [FromKeyedServices("catalog")] RestClient catalog) { /* … */ }
```

Each logical client keeps its own handlers and credentials — wiring a second client never changes the first.

## Authentication

Auth runs as a `DelegatingHandler` in the client's pipeline, so it applies to every request — including streams — without touching call sites.

### Bearer tokens (core package)

Implement `ITokenProvider`, or use the built-in `StaticTokenProvider` for a fixed token:

```csharp
public sealed class VaultTokenProvider(IVault vault) : ITokenProvider
{
    public string Scheme => "Bearer";                                           // the default
    public ValueTask<string> GetTokenAsync(CancellationToken ct) => vault.GetApiTokenAsync(ct);
    public ValueTask InvalidateAsync(CancellationToken ct) => vault.ForgetCachedTokenAsync(ct);   // optional
}

services.AddRestFlow("orders", o => o.BaseAddress = "https://api.example.com/")
        .AddTokenProvider<VaultTokenProvider>();
```

The provider is a singleton per logical client (built by the container, so it can take dependencies), and it is disposed with the container.

**On `401 Unauthorized`** the handler calls `InvalidateAsync`, fetches a token again and retries **once** — but only when that can help: the new token must differ from the one just rejected, and the request body must be replayable. Bodies up to `AuthenticationHandler.MaxRetryBufferSize` (1 MiB by default) are buffered so a one-shot upload is never retried empty; larger ones surface the `401`. Bad credentials therefore cost one request, not two.

### OAuth2 client credentials

```bash
dotnet add package AMiracle.RestFlow.Auth.OAuth
```

```csharp
services.AddRestFlow("partner", o => o.BaseAddress = "https://api.partner.com/")
        .AddOAuthClientCredentials(o =>
        {
            o.TokenEndpoint = "https://login.partner.com/oauth2/token";
            o.ClientId      = configuration["Partner:ClientId"]!;
            o.ClientSecret  = configuration["Partner:ClientSecret"]!;
            o.Scope         = "orders.read orders.write";
            o.AdditionalParameters["audience"] = "https://api.partner.com";
        });
```

| Option | Default | Notes |
|---|---|---|
| `TokenEndpoint` | — (required) | Absolute URL of the token endpoint |
| `ClientId`, `ClientSecret` | — (required) | Sent in the form body (`client_secret_post`) |
| `Scope` | `null` | Space-separated scopes |
| `AdditionalParameters` | empty | Extra form fields, such as `audience` or `resource` |
| `RefreshSkew` | 60 s | Refresh this long before `expires_in` runs out — never earlier than half the token's lifetime |
| `Scheme` | `"Bearer"` | Authorization scheme on outgoing requests |

Tokens are cached in memory; concurrent requests on an expiring token trigger **one** token-endpoint call, not one per request. A missing `expires_in` is treated as one hour. Token-endpoint failures throw `OAuthException` with the RFC 6749 `Error`, `ErrorDescription` and `StatusCode`. The token endpoint is called through its own `IHttpClientFactory` client.

### Microsoft Entra ID (MSAL)

```bash
dotnet add package AMiracle.RestFlow.Auth.Msal
```

```csharp
services.AddRestFlow("graph", o => o.BaseAddress = "https://graph.microsoft.com/v1.0/")
        .AddMsalClientCredentials(o =>
        {
            o.TenantId     = configuration["Entra:TenantId"]!;
            o.ClientId     = configuration["Entra:ClientId"]!;
            o.ClientSecret = configuration["Entra:ClientSecret"];
            o.Scopes.Add("https://graph.microsoft.com/.default");
        });
```

| Option | Default | Notes |
|---|---|---|
| `TenantId` | — (required) | Tenant id, or `organizations` |
| `ClientId` | — (required) | Application (client) id |
| `ClientSecret` | — | Required unless you supply `ConfidentialClientApplicationFactory` |
| `Scopes` | empty (≥ 1 required) | Usually a single `{resource}/.default` |
| `Authority` | `https://login.microsoftonline.com/{0}` | `{0}` is replaced by the tenant — change it for sovereign clouds |
| `Scheme` | `"Bearer"` | Authorization scheme on outgoing requests |
| `ConfidentialClientApplicationFactory` | `null` | Build the MSAL app yourself — certificates, managed identity, custom caches |

MSAL's own token cache does the caching; after a `401` the next acquisition forces a refresh instead of replaying the rejected token.

### API keys

```bash
dotnet add package AMiracle.RestFlow.Auth.ApiKey
```

```csharp
// Header (default): X-Api-Key: <key>
builder.AddApiKey(configuration["Weather:ApiKey"]!);

// Query string: ?api_key=<key>
builder.AddApiKey(key, o => { o.Name = "api_key"; o.Placement = ApiKeyPlacement.Query; });

// Scheme prefix: Authorization: ApiKey <key>
builder.AddApiKey(key, o => { o.Name = "Authorization"; o.Scheme = "ApiKey"; });

// Rotating keys from a secret store, cached for 5 minutes
builder.AddApiKey(new CachingApiKeyProvider(
    new RotatingApiKeyProvider(ct => secrets.GetAsync("weather-key", ct)),
    TimeSpan.FromMinutes(5)));
```

| Option | Default | Notes |
|---|---|---|
| `Name` | `"X-Api-Key"` | Header or query-parameter name |
| `Placement` | `Header` | `Header` or `Query` |
| `Scheme` | `null` | Header only: written as `{Scheme} {key}` |

Providers: `StaticApiKeyProvider` (a fixed key), `RotatingApiKeyProvider` (your callback, on every request), `CachingApiKeyProvider` (wraps any provider with a time-to-live; accepts a `TimeProvider` for tests), or your own `IApiKeyProvider`.

## Resilience

```bash
dotnet add package AMiracle.RestFlow.Resilience
```

```csharp
services.AddRestFlow("orders", o => o.BaseAddress = "https://api.example.com/")
        .AddRestFlowResilience();
```

This adds Microsoft's [standard resilience pipeline](https://learn.microsoft.com/dotnet/core/resilience/http-resilience): a concurrency limiter, a total request timeout, retries with exponential backoff and jitter for transient failures (`5xx`, `408`, `429`, network errors), a circuit breaker and a per-attempt timeout. Tune any stage:

```csharp
.AddRestFlowResilience(o =>
{
    o.Retry.MaxRetryAttempts = 5;
    o.AttemptTimeout.Timeout = TimeSpan.FromSeconds(5);
    o.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(60);
});
```

Handlers run in the order you register them, the first one outermost. Calling `AddRestFlowResilience()` **before** an auth extension puts the retries outside auth, so every attempt is authenticated with the current token.

## Field masks (sparse fieldsets)

Many APIs let you ask for only the fields you need (`?fields=id,customer.name`). `FieldMask<T>` builds those selectors from lambdas, so a rename is a compile error instead of a silent bug:

```csharp
var mask = FieldMask<Order>.For(o => o.Id, o => o.Total, o => o.Customer.Name);

var order = await client.Request("orders/{id}")
    .WithPath("id", 42)
    .WithFieldMask(mask)
    .GetAsync<Order>(ct);
```

Each path segment uses the property's `[JsonPropertyName]` when it has one — the name on the wire — and the C# name otherwise.

| Building a mask | |
|---|---|
| `FieldMask<T>.For(x => x.A, x => x.B.C)` | From member-access lambdas; nested paths are dotted |
| `FieldMask<T>.FromPaths("id", "customer.name")` | From raw wire paths, unvalidated |
| `FieldMask<T>.Create().Include(…).Exclude(…)` | Chain lambdas or strings |
| `a.UnionWith(b)`, `a.ExceptWith(b)`, `FieldMask<T>.Union(a, b)` | Combine masks |
| `mask.Paths`, `mask.Count`, `mask.IsEmpty` | Inspect it (an empty mask adds nothing to the request) |

**How it goes on the wire:**

| Formatter | Output | Typical servers |
|---|---|---|
| `FieldMaskFormatters.RepeatedKey` *(default)* | `?fields=id&fields=customer.name` | ASP.NET Core model binding |
| `FieldMaskFormatters.CommaSeparated` | `?fields=id%2Ccustomer.name` | Google APIs, OData-style, Stripe, Twilio |
| `FieldMaskFormatters.BracketArray` | `?fields%5B%5D=id&fields%5B%5D=customer.name` — `fields[]`, URL-encoded | PHP and Rails |

Set the formatter and key once in [`RestClientOptions`](#configuration-reference), or per request: `WithFieldMask(mask, key: "select", formatter: FieldMaskFormatters.CommaSeparated)`.

**Inside a JSON body** — register `FieldMaskJsonConverterFactory` and a `FieldMask<T>` property is written as `["id","customer.name"]` (and read back the same way):

```csharp
options.JsonOptions.Converters.Add(new FieldMaskJsonConverterFactory());
await client.PatchAsync("orders/{id}", new { order = changes, updateMask = mask }, ("id", 42));
```

**Without reflection (AOT)** — lambdas are inspected at runtime. For a reflection-free path, add the source generator and mark your types:

```bash
dotnet add package AMiracle.RestFlow.Gen.FieldMask
```

```csharp
[GenerateFieldsOf]
public sealed record Pet(long Id, [property: JsonPropertyName("pet_name")] string Name);

var mask = FieldMask<Pet>.Create().Include(FieldsOf.Pet.Id).Include(FieldsOf.Pet.Name);   // "Id", "pet_name"
```

## Partial updates: merge patch and JSON Patch

**Partial objects** — send only what changes; the body goes out as `application/json`, which every server framework parses:

```csharp
await client.Request("orders/{id}").WithPath("id", 42).PatchAsync(new { status = "shipped" });
```

**Merge patch (RFC 7396)** — if your API wants the body labelled as a merge patch, say so once:

```csharp
services.AddRestFlow("orders", o => o.PatchMediaType = "application/merge-patch+json");
```

Check your server first: ASP.NET Core, Spring, Flask, FastAPI and Laravel parse `application/merge-patch+json` as JSON out of the box; Express (and NestJS on Express) leaves the body empty, Rails does not parse it into params, and Django REST Framework rejects it with `415` unless you add a parser. That is why it is not the default.

Because `null` properties are omitted by default, a partial object cannot clear a field unless you include the property explicitly. When you need that, or need precise array edits, use JSON Patch.

**JSON Patch (RFC 6902)** — build a document and pass it as the body; it is sent as `application/json-patch+json`:

```csharp
using AMiracle.RestFlow.Patches;

var patch = JsonPatch.Operations()
    .Test("/version", 7)                 // fail the whole patch if someone else changed it
    .Replace("/status", "shipped")
    .Add("/tags/-", "priority")
    .Remove("/discountCode")
    .Replace("/note", null)              // sets the field to null — "value": null is always written
    .Move("/draftAddress", "/address")
    .Copy("/billing/email", "/shipping/email");

await client.Request("orders/{id}").WithPath("id", 42).PatchAsync(patch, ct);
```

## Streaming: server-sent events

Read a `text/event-stream` response as an `IAsyncEnumerable`, one event at a time, as it arrives:

```csharp
// Typed and AOT-safe: each event's data deserialized through your JsonSerializerContext.
await foreach (var e in client.Request("orders/live").StreamEventsAsync(AppJsonContext.Default.Order, ct))
    Console.WriteLine($"{e.EventType}: order {e.Data.Id}");

// POST a body and stream the reply — the shape of most LLM completion APIs.
await foreach (var e in client.Request("v1/completions").StreamEventsAsync(
                   HttpMethod.Post, prompt, AppJsonContext.Default.Prompt, AppJsonContext.Default.Chunk, ct))
    Render(e.Data);

// Raw strings: for streams that mix payloads or end with a sentinel such as [DONE].
await foreach (var e in client.Request("v1/completions").StreamEventsAsync(HttpMethod.Post, prompt, AppJsonContext.Default.Prompt, ct))
{
    if (e.Data == "[DONE]") break;
    Render(JsonSerializer.Deserialize(e.Data, AppJsonContext.Default.Chunk));
}
```

Each `ServerSentEvent<T>` has `EventType` (`"message"` if the server sent none), `Data`, `LastEventId` and `ReconnectionInterval`.

- It is an ordinary RestFlow request: base address, auth, default headers and resilience all apply. `Accept: text/event-stream` is sent unless the request sets its own `Accept`.
- A non-success status throws `ApiException` before the first event. A success that is not `text/event-stream` throws `InvalidOperationException` — parsing JSON as an event stream would otherwise quietly yield nothing.
- `break` or cancellation releases the connection.
- `HttpClient.Timeout` and the resilience timeouts bound only the wait for the response headers, not the life of the stream; retries likewise cover only getting connected.
- RestFlow does not reconnect on its own — replaying a `POST` is not always safe. `LastEventId` and `ReconnectionInterval` give you what you need to resume.
- No extra dependency: the parser follows the WHATWG event-stream rules in-house.

## Native AOT and trimming

RestFlow's packages are marked `IsAotCompatible`, and a Native AOT app using them is published and run on Linux and Windows in every CI build.

The convenience overloads that take `object` bodies or a bare `<T>` use reflection-based JSON and are annotated `[RequiresUnreferencedCode]` / `[RequiresDynamicCode]`, so the compiler warns you if you call them from AOT code. Each one has a twin that takes a source-generated `JsonTypeInfo`:

```csharp
[JsonSerializable(typeof(Order))]
[JsonSerializable(typeof(CreateOrder))]
[JsonSerializable(typeof(List<Order>))]
internal partial class AppJsonContext : JsonSerializerContext;

var ctx = AppJsonContext.Default;

var order   = await client.Request("orders/{id}").WithPath("id", 42).GetAsync(ctx.Order, ct);
var created = await client.Request("orders").PostAsync(draft, ctx.CreateOrder, ctx.Order, ct);
await client.Request("orders/{id}").WithPath("id", 42).PutAsync(order, ctx.Order, ct);
var result  = await client.Request("orders").TryGetAsync(ctx.ListOrder, ct);
```

| Reflection overload | AOT-safe overload |
|---|---|
| `GetAsync<T>()` | `GetAsync(JsonTypeInfo<T>)` |
| `PostAsync<TResponse>(body)` | `PostAsync(body, JsonTypeInfo<TBody>, JsonTypeInfo<TResponse>)` |
| `PostAsync(body)` | `PostAsync(body, JsonTypeInfo<TBody>)` |
| `PostAsync<TResponse>()` | `PostAsync(JsonTypeInfo<TResponse>)` |
| `PutAsync…`, `PatchAsync…`, `SendAsync…` | the same three shapes |
| `DeleteAsync<TResponse>()` | `DeleteAsync(JsonTypeInfo<TResponse>)` |
| `TryGetAsync<T>()`, `TryPostAsync<T>(body)` | `TryGetAsync(…)`, `TryPostAsync(…)`, `TryPutAsync(…)`, `TryPatchAsync(…)` |
| `WithQuery(object)` | `WithQuery(name, value)` |
| `FieldMask<T>.For(lambda)` | `FieldsOf` constants from `AMiracle.RestFlow.Gen.FieldMask` |

Clients generated by `restflow-gen` use the AOT-safe overloads automatically.

## Generating clients from OpenAPI

`restflow-gen` reads an OpenAPI document and writes plain C# — models, one interface and implementation per tag, and a `JsonSerializerContext` — that calls RestFlow at runtime. You own the output; there is no runtime dependency on the generator.

```bash
dotnet tool install --global AMiracle.RestFlow.Gen
restflow-gen --spec https://petstore.example.com/openapi.yaml --output ./Generated --namespace Petstore --client-name Petstore
```

### Using the generated client

```csharp
services.AddRestFlow("petstore", o => o.BaseAddress = "https://petstore.example.com/");
services.AddTransient<IPets>(sp => new Pets(sp.GetRequiredKeyedService<RestClient>("petstore")));

// Inject IPets and call it — typed path, query and header parameters, AOT-safe, cancellable:
var available = await petsApi.ListPetsAsync(limit: 20, status: PetStatus.Available, cancellationToken: ct);
var pet       = await petsApi.GetPetByIdAsync(7, fields: FieldMask<Pet>.For(p => p.Id, p => p.Name));
```

### Configuration file

For anything beyond the basics, keep the settings in a `restflow-gen.json` next to your project and run `restflow-gen --config restflow-gen.json`. Inline flags override values from the file.

```json
{
  "spec": "specs/petstore.yaml",
  "output": "Generated/Petstore",
  "namespace": "Contoso.Petstore",
  "clientName": "Petstore",
  "jsonContext": true,
  "nullable": "from-spec",
  "fieldMaskKey": "fields",
  "tagRenames": { "pet": "Pets", "store": "Inventory" },
  "typeMappings": { "Money": "Contoso.Shared.Money" }
}
```

| Setting | CLI flag | Default | What it does |
|---|---|---|---|
| `spec` | `--spec` | — (required) | Path or `http(s)` URL of the OpenAPI document, JSON or YAML |
| `output` | `--output` | `Generated` | Output directory, created if missing; existing files are overwritten |
| `namespace` | `--namespace` | `Generated` | Root namespace; models go in `{namespace}.Models` |
| `clientName` | `--client-name` | `Client` | Names the JSON context: `{clientName}JsonContext` |
| `fieldMaskKey` | `--field-mask-key` | `fields` | A query parameter with this name becomes a typed `FieldMask<T>? fields` parameter |
| `jsonContext` | — | `true` | Emit the source-generated `JsonSerializerContext` and route every call through it (AOT-safe). `false` uses the reflection overloads |
| `nullable` | — | `from-spec` | `from-spec`: nullable when the schema allows `null` or the property is optional. `always` / `never` force it |
| `tagRenames` | — | `{}` | Spec tag → service name (without the `I` prefix) |
| `typeMappings` | — | `{}` | Schema name → an existing C# type to use instead of generating one |

### What gets generated

```
Generated/
├─ Models/Pet.cs, Owner.cs, PetStatus.cs …   one record (or enum) per schema
├─ IPets.cs, Pets.cs                          one interface + implementation per tag
├─ PetstoreJsonContext.cs                     source-generated JSON context
└─ README.generated.md                        spec title, version, SHA-256 and regen command
```

| OpenAPI | C# |
|---|---|
| object schema | `sealed record` with `init` properties and `[JsonPropertyName]`; `required` modifier for required properties |
| string `enum` | `enum` with the AOT-safe `[JsonConverter(typeof(JsonStringEnumConverter<T>))]` |
| `oneOf` + `discriminator` | abstract base with `[JsonPolymorphic]` / `[JsonDerivedType]` subtypes |
| `allOf` with one parent | record inheriting the parent |
| `anyOf`, `oneOf` without discriminator, multi-type schemas | `JsonElement`, with a warning |
| `additionalProperties` | `IReadOnlyDictionary<string, T>` |
| `array` | `IReadOnlyList<T>` |
| 3.0 `nullable: true` and 3.1 `type: [T, "null"]` | `T?` |
| string `enum` values | `[JsonStringEnumMemberName("in-stock")] InStock`, plus a `ToWireValue()` extension used for paths, queries and headers |
| operation | `Task<T>` method named after `operationId` + `Async`, ending in a `CancellationToken`; operations without a tag go into `Default` |
| path, query and header parameters | method parameters — required ones first, optional ones `= null` and skipped when `null`. `Accept`, `Content-Type` and `Authorization` headers are ignored, as the OpenAPI spec requires; colliding names get a suffix (`statusHeader`) |

Output is deterministic — regenerating from the same spec and config produces byte-identical files, so generated code diffs cleanly in review. Schema names that would clash with types the generated files import (`String`, `Task`, `List`…) get a `Model` suffix, with a warning.

**Not yet supported:** streaming (`text/event-stream`) operations are not generated, and cookie parameters are ignored. See the [roadmap](https://github.com/Annnnaaaa/AMiracle.RestFlow/blob/master/ROADMAP.md).

**Embedding the generator** — reference `AMiracle.RestFlow.Gen.Core` and call `new Generator().GenerateAsync(config)` to get the model and files in memory, or `GenerateToDiskAsync(config, directory)` to write them.

## Testing

```bash
dotnet add package AMiracle.RestFlow.Testing
```

`FakeHttpMessageHandler` replaces the network; `RequestRecorder` captures what your code sent.

```csharp
[Fact]
public async Task Creates_order_and_sends_tenant_header()
{
    var fake = new FakeHttpMessageHandler();
    var create = fake.When(r => r.Method == HttpMethod.Post && r.RequestUri!.AbsolutePath == "/orders")
                     .RespondJson("""{"id":101,"name":"Desk lamp"}""", HttpStatusCode.Created);

    var client = new RestClient(new HttpClient(fake) { BaseAddress = new Uri("https://api.test/") });

    var order = await client.Request("orders").WithHeader("X-Tenant", "acme").PostAsync<Order>(new { name = "Desk lamp" });

    Assert.Equal(101, order!.Id);
    Assert.Equal(1, create.HitCount);
    Assert.Equal("acme", fake.Recorder.Last!.GetHeader("X-Tenant"));
    Assert.Contains("Desk lamp", fake.Recorder.Last.BodyText);
}
```

| Fake handler | |
|---|---|
| `When(predicate)` → `Respond(status, body, contentType)`, `RespondJson(json, status)`, `RespondProblem(json, status)`, `RespondWith(async delegate)` | Rules are checked in order; the first match answers. Each rule's builder exposes `HitCount` |
| `EnqueueResponse(status, body, contentType)`, `EnqueueJson(json, status)` | Answers requests no rule matched, first in, first out |
| `DefaultStatus`, `DefaultBody`, `DefaultContentType` | The answer when nothing else applies (`200`, empty) |
| `Recorder.Requests`, `Recorder.Last`, `Recorder.Count`, `Recorder.Clear()` | Every request, with `Method`, `Uri`, `Headers`, `BodyText`, `BodyBytes` and `GetHeader(name)` |

With DI, swap the transport: `builder.ConfigurePrimaryHttpMessageHandler(() => fake)`.

## Performance

A `GET` returning a small JSON object, over an in-memory handler shared by every library, so the numbers compare client overhead rather than the network ([harness](https://github.com/Annnnaaaa/AMiracle.RestFlow/tree/master/benchmarks/AMiracle.RestFlow.Benchmarks)):

| Library | Version | Median time | Allocated per call |
|---|---|---:|---:|
| **RestFlow** | 0.3.0 | **2.0 μs** | **2.02 KB** |
| Refit | 15.2.0 | 3.2 μs | 2.43 KB |
| Flurl.Http | 4.0.2 | 19.2 μs | 4.45 KB |
| RestSharp | 114.0.0 | 20.6 μs | 30.66 KB |

RestFlow makes the call about 1.6× faster than Refit and roughly 10× faster than Flurl or RestSharp, with the smallest allocation of the four. Measured with BenchmarkDotNet 0.15.8 on .NET 10.0.14, Windows 10, Intel Core i7-8565U — a laptop, so timings move between runs; allocations do not. Run it yourself:

```bash
dotnet run -c Release --project benchmarks/AMiracle.RestFlow.Benchmarks -- --filter "*GetJsonBenchmark*"
```

## Requirements

- .NET 10.0 or later.
- The `AMiracle.RestFlow.Gen.FieldMask` source generator works with any C# compiler that supports incremental generators.

## Samples

Two runnable console apps, no network needed:

- [Quickstart](https://github.com/Annnnaaaa/AMiracle.RestFlow/tree/master/samples/AMiracle.RestFlow.Sample.Quickstart) — the 60-second tour.
- [Production](https://github.com/Annnnaaaa/AMiracle.RestFlow/tree/master/samples/AMiracle.RestFlow.Sample.Production) — DI, API-key auth and the resilience pipeline wired together.

## Contributing, roadmap and license

- Contributions are welcome — start with [CONTRIBUTING.md](https://github.com/Annnnaaaa/AMiracle.RestFlow/blob/master/CONTRIBUTING.md).
- What's next, and what's deliberately not yet: [ROADMAP.md](https://github.com/Annnnaaaa/AMiracle.RestFlow/blob/master/ROADMAP.md).
- What changed in each release: [CHANGELOG.md](https://github.com/Annnnaaaa/AMiracle.RestFlow/blob/master/CHANGELOG.md).
- Found a vulnerability? Please report it privately — see [SECURITY.md](https://github.com/Annnnaaaa/AMiracle.RestFlow/blob/master/SECURITY.md).

Released under the [MIT License](https://github.com/Annnnaaaa/AMiracle.RestFlow/blob/master/LICENSE).
