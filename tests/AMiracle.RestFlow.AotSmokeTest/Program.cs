// A deliberately tiny program that references every hot code path we advertise as AOT-safe.
// It makes no *real* network calls, but it does run complete request/response round-trips over an
// in-memory handler: building the request, serializing a body through a source-generated
// JsonSerializerContext, deserializing the response, and reading a problem-details failure.
// Its purpose is to force the AOT compiler to emit that code so trim / AOT warnings surface at
// `dotnet publish` time rather than later in a consumer's CI — and to prove the path actually works.

using System.Net;
using System.Text;
using System.Text.Json.Serialization;
using AMiracle.RestFlow;
using AMiracle.RestFlow.Auth.ApiKey;
using AMiracle.RestFlow.DependencyInjection;
using AMiracle.RestFlow.FieldMask;
using AMiracle.RestFlow.Resilience;
using AMiracle.RestFlow.Testing;
using Microsoft.Extensions.DependencyInjection;

// --- Service wiring (DI + handler pipeline). Never actually hits the network. ---
var services = new ServiceCollection();
var builder = services.AddRestFlow("smoke", o =>
{
    o.BaseAddress = "https://example.invalid/";
    o.FieldMaskFormatter = FieldMaskFormatters.CommaSeparated;
});
builder.AddApiKey("example-key");
builder.AddRestFlowResilience();

using var sp = services.BuildServiceProvider();
var client = sp.GetRequiredService<RestClient>();

// --- Request building (no network) ---
var mask = FieldMask<Pet>.Create()
    .Include(p => p.Id)
    .Include(p => p.Name)
    .Exclude(p => p.Id);

var request = client
    .Request("pets/{id}")
    .WithPath("id", 42)
    .WithQuery("expand", "owner")
    .WithHeader("X-Tenant", "acme")
    .WithFieldMask(mask);

if (request is null) throw new InvalidOperationException("Request builder returned null.");

// --- FieldMask formatter (no network) ---
var target = new List<KeyValuePair<string, string>>();
FieldMaskFormatters.CommaSeparated.Format("fields", mask.Paths, target);
if (target.Count == 0) throw new InvalidOperationException("CommaSeparated formatter produced nothing.");

// --- Problem details construction (exercises the wire DTO path) ---
var problem = new ProblemDetails
{
    Title = "AOT smoke",
    Status = (int)HttpStatusCode.BadRequest,
};

// --- Round-trips over an in-memory handler ---
var fake = new FakeHttpMessageHandler();
fake.When(r => r.Method == HttpMethod.Get && r.RequestUri!.AbsolutePath == "/pets/42")
    .RespondJson("""{"id":42,"name":"Fido"}""");
fake.When(r => r.Method == HttpMethod.Post && r.RequestUri!.AbsolutePath == "/pets")
    .RespondJson("""{"id":7,"name":"Rex"}""", HttpStatusCode.Created);
// An empty 200 with no Content-Length: must deserialize to null, not throw.
fake.When(r => r.RequestUri!.AbsolutePath == "/pets/empty")
    .RespondWith((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
    {
        Content = new StreamContent(new MemoryStream([])),
    }));
fake.When(r => r.RequestUri!.AbsolutePath == "/pets/missing")
    .RespondProblem("""{"title":"Not Found","status":404,"detail":"no such pet"}""", HttpStatusCode.NotFound);
fake.When(r => r.RequestUri!.AbsolutePath == "/pets/live")
    .RespondWith((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
    {
        Content = new StringContent(
            "id: 1\ndata: {\"id\":1,\"name\":\"Fido\"}\n\nid: 2\ndata: {\"id\":2,\"name\":\"Rex\"}\n\n",
            Encoding.UTF8,
            "text/event-stream"),
    }));

var rest = new RestClient(new HttpClient(fake) { BaseAddress = new Uri("https://example.invalid/") });

var fetched = await rest.Request("pets/{id}").WithPath("id", 42)
    .GetAsync(SmokeJsonContext.Default.Pet);
if (fetched is not { Id: 42, Name: "Fido" })
    throw new InvalidOperationException($"GET round-trip returned '{fetched}'.");

var created = await rest.Request("pets")
    .PostAsync(new Pet(0, "Rex"), SmokeJsonContext.Default.Pet, SmokeJsonContext.Default.Pet);
if (created is not { Id: 7, Name: "Rex" })
    throw new InvalidOperationException($"POST round-trip returned '{created}'.");

var empty = await rest.Request("pets/empty").GetAsync(SmokeJsonContext.Default.Pet);
if (empty is not null)
    throw new InvalidOperationException("An empty 200 body should deserialize to null.");

var missing = await rest.Request("pets/missing").TryGetAsync(SmokeJsonContext.Default.Pet);
if (missing.IsSuccess || missing.StatusCode != HttpStatusCode.NotFound || missing.Problem?.Detail != "no such pet")
    throw new InvalidOperationException("Problem-details failure was not surfaced.");

var streamed = new List<Pet>();
await foreach (var e in rest.Request("pets/live").StreamEventsAsync(SmokeJsonContext.Default.Pet))
    streamed.Add(e.Data);
if (streamed is not [{ Id: 1, Name: "Fido" }, { Id: 2, Name: "Rex" }])
    throw new InvalidOperationException($"Event stream yielded {streamed.Count} pets.");

Console.WriteLine($"AOT smoke OK. mask=\"{target[0].Value}\" problem=\"{problem.Title}\" pet=\"{fetched.Name}\" streamed={streamed.Count}");

// Consumer-shape DTO used for field-mask expression building and the JSON round-trips.
public sealed record Pet(long Id, string Name);

/// <summary>The AOT-safe serialization path a consumer would generate (or hand-write).</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(Pet))]
internal partial class SmokeJsonContext : JsonSerializerContext;
