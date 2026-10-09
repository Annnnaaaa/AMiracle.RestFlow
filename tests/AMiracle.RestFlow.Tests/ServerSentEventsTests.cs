using System.Net;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Xunit;

namespace AMiracle.RestFlow.Tests;

/// <summary>
/// Streaming through the RestFlow pipeline: request shape, error handling before the first event,
/// typed deserialization, and connection lifetime.
/// </summary>
public class ServerSentEventsTests
{
    private static (RestClient Client, TestHttpMessageHandler Handler) MakeClient(Func<HttpResponseMessage> respond)
    {
        var handler = new TestHttpMessageHandler { Responder = (_, _) => Task.FromResult(respond()) };
        var client = new RestClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.example.com/") });
        return (client, handler);
    }

    private static HttpResponseMessage EventStream(string wire, HttpStatusCode status = HttpStatusCode.OK) => new(status)
    {
        Content = new StringContent(wire, Encoding.UTF8, "text/event-stream"),
    };

    private static async Task<List<T>> CollectAsync<T>(IAsyncEnumerable<T> source)
    {
        var items = new List<T>();
        await foreach (var item in source) items.Add(item);
        return items;
    }

    [Fact]
    public async Task Raw_stream_yields_each_event()
    {
        var (client, _) = MakeClient(() => EventStream("event: tick\ndata: 1\n\nid: 9\ndata: 2\n\n"));

        var events = await CollectAsync(client.Request("ticks").StreamEventsAsync());

        events.Should().Equal(
            new ServerSentEvent<string>("tick", "1", null, null),
            new ServerSentEvent<string>("message", "2", "9", null));
    }

    [Fact]
    public async Task Typed_stream_deserializes_each_event_with_the_type_info()
    {
        var (client, _) = MakeClient(() => EventStream(
            "data: {\"id\":1,\"name\":\"a\"}\n\ndata: {\"id\":2,\"name\":\"b\"}\n\n"));

        var events = await CollectAsync(client.Request("orders/live").StreamEventsAsync(Ctx.Default.Order));

        events.Select(e => e.Data).Should().Equal(new Order(1, "a"), new Order(2, "b"));
    }

    [Fact]
    public async Task Request_asks_for_an_event_stream()
    {
        var (client, handler) = MakeClient(() => EventStream("data: x\n\n"));

        await CollectAsync(client.Request("ticks").StreamEventsAsync());

        handler.LastRequest!.Method.Should().Be(HttpMethod.Get);
        handler.LastRequest.Headers.Accept.Select(a => a.MediaType).Should().Equal("text/event-stream");
    }

    [Fact]
    public async Task A_client_wide_default_accept_does_not_leak_into_streams()
    {
        var handler = new TestHttpMessageHandler { Responder = (_, _) => Task.FromResult(EventStream("data: x\n\n")) };
        var options = new RestClientOptions { BaseAddress = "https://api.example.com/" };
        options.DefaultHeaders["Accept"] = "application/json";
        var client = new RestClient(new HttpClient(handler), options);

        await CollectAsync(client.Request("ticks").StreamEventsAsync());

        handler.LastRequest!.Headers.Accept.Select(a => a.MediaType).Should().Equal("text/event-stream");
    }

    [Fact]
    public async Task An_accept_header_the_caller_set_is_kept()
    {
        var (client, handler) = MakeClient(() => EventStream("data: x\n\n"));

        await CollectAsync(client.Request("ticks").WithHeader("Accept", "text/event-stream;q=1, */*;q=0.1").StreamEventsAsync());

        handler.LastRequest!.Headers.Accept.Select(a => a.MediaType).Should().Equal("text/event-stream", "*/*");
    }

    [Fact]
    public async Task Post_stream_sends_the_typed_body()
    {
        // The LLM-style shape: POST a prompt, read back a stream of chunks.
        var (client, handler) = MakeClient(() => EventStream("data: {\"id\":5,\"name\":\"reply\"}\n\n"));

        var events = await CollectAsync(client.Request("completions")
            .StreamEventsAsync(HttpMethod.Post, new CreateOrder("prompt"), Ctx.Default.CreateOrder, Ctx.Default.Order));

        handler.LastRequest!.Method.Should().Be(HttpMethod.Post);
        (await handler.LastRequest.Content!.ReadAsStringAsync()).Should().Be("""{"name":"prompt"}""");
        events.Single().Data.Should().Be(new Order(5, "reply"));
    }

    [Fact]
    public async Task Post_stream_can_read_raw_events()
    {
        var (client, handler) = MakeClient(() => EventStream("data: plain text\n\n"));

        var events = await CollectAsync(client.Request("completions")
            .StreamEventsAsync(HttpMethod.Post, new CreateOrder("prompt"), Ctx.Default.CreateOrder));

        handler.LastRequest!.Method.Should().Be(HttpMethod.Post);
        events.Single().Data.Should().Be("plain text");
    }

    [Fact]
    public async Task Error_status_throws_ApiException_before_any_event()
    {
        var (client, _) = MakeClient(() => new HttpResponseMessage(HttpStatusCode.TooManyRequests)
        {
            Content = new StringContent("""{"title":"Slow down","status":429,"detail":"rate limited"}""", Encoding.UTF8, "application/problem+json"),
        });

        var received = new List<ServerSentEvent<string>>();
        Func<Task> act = async () =>
        {
            await foreach (var e in client.Request("ticks").StreamEventsAsync()) received.Add(e);
        };

        var ex = await act.Should().ThrowAsync<ApiException>();
        ex.Which.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        ex.Which.Problem!.Detail.Should().Be("rate limited");
        received.Should().BeEmpty();
    }

    [Fact]
    public async Task A_success_that_is_not_an_event_stream_fails_loudly()
    {
        // Parsed as SSE, a JSON body has no field lines and would silently yield zero events.
        var (client, _) = MakeClient(() => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"items":[]}""", Encoding.UTF8, "application/json"),
        });

        Func<Task> act = () => CollectAsync(client.Request("ticks").StreamEventsAsync());

        (await act.Should().ThrowAsync<InvalidOperationException>())
            .WithMessage("*text/event-stream*application/json*");
    }

    [Fact]
    public async Task A_response_without_a_content_type_is_still_read()
    {
        var (client, _) = MakeClient(() => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent("data: x\n\n"u8.ToArray()),
        });

        var events = await CollectAsync(client.Request("ticks").StreamEventsAsync());

        events.Single().Data.Should().Be("x");
    }

    [Fact]
    public async Task Non_json_data_in_a_typed_stream_throws_JsonException()
    {
        var (client, _) = MakeClient(() => EventStream("data: [DONE]\n\n"));

        Func<Task> act = () => CollectAsync(client.Request("orders/live").StreamEventsAsync(Ctx.Default.Order));

        await act.Should().ThrowAsync<JsonException>();
    }

    [Fact]
    public async Task Breaking_out_early_releases_the_response_body()
    {
        var body = new DisposalTrackingStream("data: 1\n\ndata: 2\n\n"u8.ToArray());
        var (client, _) = MakeClient(() =>
        {
            var res = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(body) };
            res.Content.Headers.ContentType = new("text/event-stream");
            return res;
        });

        await foreach (var _ in client.Request("ticks").StreamEventsAsync())
            break;

        body.Disposed.Should().BeTrue("an abandoned stream must release its connection");
    }

    [Fact]
    public async Task Cancellation_ends_a_stream_that_never_closes()
    {
        var (client, _) = MakeClient(() =>
        {
            var res = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StreamContent(new NeverEndingStream("data: first\n\n"u8.ToArray())),
            };
            res.Content.Headers.ContentType = new("text/event-stream");
            return res;
        });

        using var cts = new CancellationTokenSource();
        var received = new List<string>();
        Func<Task> act = async () =>
        {
            await foreach (var e in client.Request("ticks").StreamEventsAsync(cts.Token))
            {
                received.Add(e.Data);
                cts.Cancel(); // the next read blocks forever unless the token reaches it
            }
        };

        await act.Should().ThrowAsync<OperationCanceledException>();
        received.Should().Equal("first");
    }

    private sealed class DisposalTrackingStream(byte[] bytes) : MemoryStream(bytes)
    {
        public bool Disposed { get; private set; }

        protected override void Dispose(bool disposing)
        {
            Disposed = true;
            base.Dispose(disposing);
        }
    }

    /// <summary>Delivers a prefix, then blocks every read until the read's token is cancelled.</summary>
    private sealed class NeverEndingStream(byte[] prefix) : Stream
    {
        private int _position;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_position < prefix.Length)
            {
                int n = Math.Min(buffer.Length, prefix.Length - _position);
                prefix.AsMemory(_position, n).CopyTo(buffer);
                _position += n;
                return n;
            }
            await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(false);
            return 0;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException("async only");
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
