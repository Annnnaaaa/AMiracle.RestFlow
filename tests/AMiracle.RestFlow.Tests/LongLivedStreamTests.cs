using AMiracle.RestFlow.TestSupport;
using FluentAssertions;
using Xunit;

namespace AMiracle.RestFlow.Tests;

/// <summary>
/// A stream outlives any sensible request timeout. These run against a real socket because a
/// timeout acts on the network read — a fake handler would pass whatever the truth is.
/// </summary>
/// <remarks>
/// <see cref="HttpClient.Timeout"/> covers getting the response headers, nothing after. So the
/// budgets here are generous on purpose: on a loaded machine (the whole solution's test hosts at
/// once) merely obtaining a loopback connection has taken over a second, and a tight timeout
/// then fires before headers — correct behavior, but it says nothing about the stream.
/// </remarks>
public class LongLivedStreamTests
{
    [Fact]
    public async Task HttpClient_timeout_does_not_cut_a_stream_that_outlives_it()
    {
        var timeout = TimeSpan.FromSeconds(3);
        // The body alone runs past the timeout, however quickly the headers arrive.
        await using var server = new SseTestServer(eventCount: 10, interval: TimeSpan.FromMilliseconds(500));
        server.StreamDuration.Should().BeGreaterThan(timeout, "the probe only means something if the stream outlives the timeout");

        var client = new RestClient(new HttpClient { BaseAddress = server.BaseAddress, Timeout = timeout });

        var ids = new List<string?>();
        await foreach (var e in client.Request("stream").StreamEventsAsync())
            ids.Add(e.LastEventId);

        ids.Should().Equal("1", "2", "3", "4", "5", "6", "7", "8", "9", "10");
    }

    [Fact]
    public async Task HttpClient_timeout_still_bounds_the_wait_for_headers()
    {
        // The other half of the contract: a server that never answers cannot hang the caller.
        await using var server = new SseTestServer(eventCount: 1, interval: TimeSpan.Zero, headerDelay: TimeSpan.FromSeconds(5));
        var client = new RestClient(new HttpClient { BaseAddress = server.BaseAddress, Timeout = TimeSpan.FromMilliseconds(500) });

        Func<Task> act = async () =>
        {
            await foreach (var _ in client.Request("stream").StreamEventsAsync()) { }
        };

        (await act.Should().ThrowAsync<TaskCanceledException>())
            .WithInnerException<TimeoutException>();
    }
}
