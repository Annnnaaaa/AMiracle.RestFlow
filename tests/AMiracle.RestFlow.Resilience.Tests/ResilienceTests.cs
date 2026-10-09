using System.Net;
using AMiracle.RestFlow.DependencyInjection;
using AMiracle.RestFlow.Resilience;
using AMiracle.RestFlow.Testing;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AMiracle.RestFlow.Resilience.Tests;

public class ResilienceTests
{
    [Fact]
    public async Task Retries_on_transient_500_and_eventually_succeeds()
    {
        var fake = new FakeHttpMessageHandler();
        var call = 0;
        fake.When(_ => true).RespondWith((_, _) =>
        {
            call++;
            return Task.FromResult(new HttpResponseMessage(call < 3 ? HttpStatusCode.InternalServerError : HttpStatusCode.OK)
            {
                Content = new StringContent("", System.Text.Encoding.UTF8, "application/json"),
            });
        });

        var services = new ServiceCollection();
        services.AddRestFlow("svc", o => o.BaseAddress = "https://api.example.com/")
            .AddRestFlowResilience(r =>
            {
                r.Retry.MaxRetryAttempts = 4;
                r.Retry.UseJitter = false;
                r.Retry.Delay = TimeSpan.FromMilliseconds(1);
                r.AttemptTimeout.Timeout = TimeSpan.FromSeconds(10);
                r.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(30);
                r.CircuitBreaker.FailureRatio = 0.99;
                r.CircuitBreaker.MinimumThroughput = 100;
            })
            .ConfigurePrimaryHttpMessageHandler(() => fake);

        using var sp = services.BuildServiceProvider();
        var client = sp.GetRequiredService<RestClient>();

        await client.DeleteAsync("ping");

        call.Should().Be(3); // two failures, then a success
    }

    [Fact]
    public async Task Standard_pipeline_timeouts_do_not_cut_a_stream_that_outlives_them()
    {
        // Real socket: the attempt and total timeouts act on the network read, which a fake
        // handler would never exercise.
        // Generous budgets: under a loaded test run, merely connecting has taken over a second, and
        // a timeout that fires before headers says nothing about the stream. The body alone still
        // runs well past both timeouts.
        await using var server = new TestSupport.SseTestServer(eventCount: 10, interval: TimeSpan.FromMilliseconds(500));
        var total = TimeSpan.FromSeconds(3);
        server.StreamDuration.Should().BeGreaterThan(total, "the probe only means something if the stream outlives the timeouts");

        var services = new ServiceCollection();
        services.AddRestFlow("svc", o => o.BaseAddress = server.BaseAddress.ToString())
            .AddRestFlowResilience(r =>
            {
                r.AttemptTimeout.Timeout = TimeSpan.FromSeconds(3);
                r.TotalRequestTimeout.Timeout = total;
                r.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(10); // must be >= 2x the attempt timeout
            });

        using var sp = services.BuildServiceProvider();
        var client = sp.GetRequiredService<RestClient>();

        var ids = new List<string?>();
        await foreach (var e in client.Request("stream").StreamEventsAsync())
            ids.Add(e.LastEventId);

        ids.Should().Equal("1", "2", "3", "4", "5", "6", "7", "8", "9", "10");
    }

    [Fact]
    public async Task Succeeds_without_retries_on_2xx()
    {
        var fake = new FakeHttpMessageHandler { DefaultStatus = HttpStatusCode.OK };

        var services = new ServiceCollection();
        services.AddRestFlow("svc", o => o.BaseAddress = "https://api.example.com/")
            .AddRestFlowResilience()
            .ConfigurePrimaryHttpMessageHandler(() => fake);

        using var sp = services.BuildServiceProvider();
        var client = sp.GetRequiredService<RestClient>();

        await client.DeleteAsync("ping");

        fake.Recorder.Count.Should().Be(1);
    }
}
