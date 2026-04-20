// Quickstart sample — the 60-second tour of AMiracle.RestFlow against a fake server.
// Runs deterministically with no network. Use `dotnet run --project samples/...`.

using System.Net;
using AMiracle.RestFlow;
using AMiracle.RestFlow.FieldMask;
using AMiracle.RestFlow.Testing;

// 1. Stand up a fake backend — three canned routes with predictable bodies.
var fake = new FakeHttpMessageHandler();

fake.When(r => r.Method == HttpMethod.Get && r.RequestUri!.AbsolutePath == "/pets/42")
    .RespondJson("""{"id":42,"name":"Kirby","status":"Available"}""");

fake.When(r => r.Method == HttpMethod.Post && r.RequestUri!.AbsolutePath == "/pets")
    .RespondJson("""{"id":101,"name":"Rex","status":"Available"}""", HttpStatusCode.Created);

fake.When(r => r.Method == HttpMethod.Get && r.RequestUri!.AbsolutePath == "/pets/404")
    .RespondProblem("""{"type":"about:blank","title":"Not Found","status":404}""", HttpStatusCode.NotFound);

// 2. Build a RestClient the simple way — no DI required for a sample.
var http = new HttpClient(fake) { BaseAddress = new Uri("https://api.example.com/") };
var client = new RestClient(http);

// 3. Throwing path — grab a pet by ID.
var pet = await client.GetAsync<Pet>("pets/{id}", ("id", 42));
Console.WriteLine($"GET /pets/42 -> #{pet!.Id} {pet.Name} ({pet.Status})");

// 4. Fluent path — POST with a typed body, get the created resource back.
var created = await client
    .Request("pets")
    .PostAsync<Pet>(new Pet(0, "Rex", "Available"));
Console.WriteLine($"POST /pets -> #{created!.Id} {created.Name}");

// 5. Non-throwing path — TryGetAsync returns an ApiResult<T> you can branch on.
var result = await client.Request("pets/{id}").WithPath("id", 404).TryGetAsync<Pet>();
if (!result.IsSuccess)
    Console.WriteLine($"TryGet /pets/404 -> {(int)result.StatusCode} {result.Problem?.Title}");

// 6. FieldMask — strongly-typed partial-response selector, rendered as ?fields=...
var mask = FieldMask<Pet>.Create()
    .Include(p => p.Name)
    .Include(p => p.Status);

var partial = client.Request("pets/{id}")
    .WithPath("id", 42)
    .WithFieldMask(mask);
Console.WriteLine($"Mask paths: [{string.Join(", ", mask.Paths)}]");

// 7. Inspect what actually went over the wire — the fake handler records every request.
Console.WriteLine($"\nFake handler saw {fake.Recorder.Requests.Count} request(s):");
foreach (var req in fake.Recorder.Requests)
    Console.WriteLine($"  {req.Method} {req.Uri?.PathAndQuery}");

public sealed record Pet(long Id, string Name, string Status);
