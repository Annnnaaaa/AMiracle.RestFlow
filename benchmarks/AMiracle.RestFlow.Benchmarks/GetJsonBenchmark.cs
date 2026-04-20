using System.Net.Http;
using System.Threading.Tasks;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;
using Flurl.Http;
using Flurl.Http.Configuration;
using Refit;
using RestSharp;

namespace AMiracle.RestFlow.Benchmarks;

/// <summary>
/// Measures GET + JSON deserialization overhead for RestFlow against RestSharp, Flurl.Http, and Refit.
/// The transport is fixed (an in-memory <see cref="CannedHandler"/>) so differences reflect the client
/// library itself — URL templating, header assembly, response parsing, allocation profile — not the
/// network. Run with: <c>dotnet run -c Release --project benchmarks/AMiracle.RestFlow.Benchmarks -- --filter *GetJsonBenchmark*</c>.
/// </summary>
[MemoryDiagnoser]
[SimpleJob(RuntimeMoniker.Net80)]
public class GetJsonBenchmark
{
    private HttpClient _http = null!;
    private RestClient _restFlow = null!;
    private RestSharp.RestClient _restSharp = null!;
    private IFlurlClient _flurl = null!;
    private IPetApi _refit = null!;

    [GlobalSetup]
    public void Setup()
    {
        _http = new HttpClient(new CannedHandler()) { BaseAddress = new System.Uri("https://api.example.com/") };

        // RestFlow — wraps the shared HttpClient.
        _restFlow = new RestClient(_http);

        // RestSharp — also given the shared HttpClient so transport is equivalent.
        var rsOptions = new RestSharp.RestClientOptions("https://api.example.com/");
        _restSharp = new RestSharp.RestClient(_http, rsOptions, disposeHttpClient: false);

        // Flurl.Http — wrap the shared HttpClient.
        _flurl = new FlurlClient(_http);

        // Refit — build against the shared HttpClient so interface dispatch is all we measure.
        _refit = RestService.For<IPetApi>(_http);
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _flurl.Dispose();
        _restSharp.Dispose();
        _http.Dispose();
    }

    [Benchmark(Baseline = true)]
    public async Task<Pet?> RestFlow()
        => await _restFlow.GetAsync<Pet>("pets/{id}", ("id", 42));

    [Benchmark]
    public async Task<Pet?> RestSharp()
    {
        var req = new RestRequest("pets/{id}").AddUrlSegment("id", 42);
        return await _restSharp.GetAsync<Pet>(req);
    }

    [Benchmark]
    public async Task<Pet?> Flurl()
        => await _flurl.Request("pets", 42).GetJsonAsync<Pet>();

    [Benchmark]
    public async Task<Pet> Refit()
        => await _refit.GetPet(42);
}

public interface IPetApi
{
    [Get("/pets/{id}")]
    Task<Pet> GetPet(long id);
}
