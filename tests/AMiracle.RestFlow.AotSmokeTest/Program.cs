// A deliberately tiny program that references every hot code path we advertise as AOT-safe.
// It does not make real HTTP calls — its purpose is to force the AOT compiler to emit code
// for the request-building, field-mask formatting, and problem-details paths so trim / AOT
// warnings surface at `dotnet publish` time rather than later in a consumer's CI.

using System.Net;
using AMiracle.RestFlow;
using AMiracle.RestFlow.Auth.ApiKey;
using AMiracle.RestFlow.DependencyInjection;
using AMiracle.RestFlow.FieldMask;
using AMiracle.RestFlow.Resilience;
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

Console.WriteLine($"AOT smoke OK. mask=\"{target[0].Value}\" problem=\"{problem.Title}\"");

// Consumer-shape DTO used only for field-mask expression building.
public sealed record Pet(long Id, string Name);
