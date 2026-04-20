// Production-wiring sample — what your Program.cs looks like when you combine
// DI, IHttpClientFactory, API-key auth, and the standard resilience pipeline.
// Uses the Testing fake handler so the run is deterministic (no network).

using System.Net;
using AMiracle.RestFlow;
using AMiracle.RestFlow.Auth.ApiKey;
using AMiracle.RestFlow.DependencyInjection;
using AMiracle.RestFlow.Resilience;
using AMiracle.RestFlow.Testing;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();

// 1. Fake handler — stands in for the backend. In real code you'd omit this block
//    entirely; the rest of the wiring is unchanged.
var fake = new FakeHttpMessageHandler();
fake.When(r => r.RequestUri!.AbsolutePath == "/pets/7")
    .RespondJson("""{"id":7,"name":"Spot"}""");
// First call on this route 503s; resilience retries and the second call wins.
fake.When(r => r.RequestUri!.AbsolutePath == "/pets/flaky")
    .RespondWith((_, _) =>
    {
        var status = Volatile.Read(ref FlakyCounter) == 0 ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK;
        Interlocked.Increment(ref FlakyCounter);
        var res = new HttpResponseMessage(status);
        if (status == HttpStatusCode.OK)
            res.Content = new StringContent("""{"id":99,"name":"Lucky"}""", System.Text.Encoding.UTF8, "application/json");
        return Task.FromResult(res);
    });

// 2. Register the logical client. `AddRestFlow` returns an `IHttpClientBuilder`
//    that composes with the standard Microsoft.Extensions.Http extension methods.
var builder = services.AddRestFlow("petstore", o =>
{
    o.BaseAddress = "https://api.example.com/";
    o.DefaultHeaders["User-Agent"] = "amiracle-sample/1.0";
});

// 3. Auth — a static API key attached to every outgoing request.
builder.AddApiKey("prod-secret-dont-hardcode");

// 4. Resilience — standard retry + circuit-breaker + timeout pipeline.
builder.AddRestFlowResilience();

// 5. Swap the transport to our fake for the sample run.
builder.ConfigurePrimaryHttpMessageHandler(() => fake);

await using var sp = services.BuildServiceProvider();

// 6. Resolve the named RestClient. In app code, inject it into your service.
var client = sp.GetRequiredService<RestClient>();

// 7. Happy path.
var pet = await client.GetAsync<Pet>("pets/{id}", ("id", 7));
Console.WriteLine($"GET /pets/7 -> #{pet!.Id} {pet.Name}");

// 8. Flaky path — first 503, second 200. Resilience retries transparently.
var lucky = await client.GetAsync<Pet>("pets/flaky");
Console.WriteLine($"GET /pets/flaky -> #{lucky!.Id} {lucky.Name} (after {FlakyCounter} attempt(s))");

// 9. Every outgoing request carried the static API key header.
var sawKey = fake.Recorder.Requests.All(r => r.GetHeader("X-Api-Key") == "prod-secret-dont-hardcode");
Console.WriteLine($"Every request carried X-Api-Key: {sawKey}");

public sealed record Pet(long Id, string Name);

public static partial class Program
{
    // Module-level flag so the fake RespondWith lambda can flip state across retries.
    public static int FlakyCounter;
}
