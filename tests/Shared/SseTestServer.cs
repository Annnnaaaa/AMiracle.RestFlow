using System.Net;
using System.Net.Sockets;
using System.Text;

namespace AMiracle.RestFlow.TestSupport;

/// <summary>
/// Minimal real HTTP/1.1 server on a loopback socket that answers every request with a slow
/// <c>text/event-stream</c>: <c>eventCount</c> events, <c>interval</c> apart, then closes.
/// A fake <see cref="HttpMessageHandler"/> cannot answer "does a timeout cut a long-lived
/// stream?" — timeouts act on the real socket read — so these tests need actual bytes on a wire.
/// </summary>
internal sealed class SseTestServer : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _accepting;
    private readonly int _eventCount;
    private readonly TimeSpan _interval;
    private readonly TimeSpan _headerDelay;

    /// <param name="eventCount">Events sent per request before the server closes the connection.</param>
    /// <param name="interval">Pause before each event.</param>
    /// <param name="headerDelay">How long to sit on the request before sending response headers.</param>
    public SseTestServer(int eventCount, TimeSpan interval, TimeSpan headerDelay = default)
    {
        _eventCount = eventCount;
        _interval = interval;
        _headerDelay = headerDelay;
        _listener.Start();
        BaseAddress = new Uri($"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/");
        _accepting = AcceptLoopAsync();
    }

    public Uri BaseAddress { get; }

    /// <summary>How long one full stream takes to deliver.</summary>
    public TimeSpan StreamDuration => _interval * _eventCount;

    private async Task AcceptLoopAsync()
    {
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                var socket = await _listener.AcceptSocketAsync(_stop.Token).ConfigureAwait(false);
                _ = ServeAsync(socket);
            }
        }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
    }

    private async Task ServeAsync(Socket socket)
    {
        using (socket)
        await using (var stream = new NetworkStream(socket, ownsSocket: false))
        {
            try
            {
                await ReadRequestHeadAsync(stream).ConfigureAwait(false);
                if (_headerDelay > TimeSpan.Zero)
                    await Task.Delay(_headerDelay, _stop.Token).ConfigureAwait(false);

                // No Content-Length and Connection: close — the body runs until the socket closes,
                // the same framing a long-lived stream behind a simple proxy uses.
                var head = "HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nCache-Control: no-cache\r\nConnection: close\r\n\r\n";
                await stream.WriteAsync(Encoding.ASCII.GetBytes(head), _stop.Token).ConfigureAwait(false);

                for (int i = 1; i <= _eventCount; i++)
                {
                    await Task.Delay(_interval, _stop.Token).ConfigureAwait(false);
                    await stream.WriteAsync(Encoding.UTF8.GetBytes($"id: {i}\ndata: {i}\n\n"), _stop.Token).ConfigureAwait(false);
                    await stream.FlushAsync(_stop.Token).ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (ex is IOException or SocketException or OperationCanceledException)
            {
                // Client went away (e.g. a timeout fired) — that is what the tests are probing.
            }
        }
    }

    private static async Task ReadRequestHeadAsync(Stream stream)
    {
        // Read until the blank line that ends the request head; the bodies these tests send are
        // small and ignored.
        var buffer = new byte[8192];
        var seen = new StringBuilder();
        while (!seen.ToString().Contains("\r\n\r\n", StringComparison.Ordinal))
        {
            int n = await stream.ReadAsync(buffer).ConfigureAwait(false);
            if (n == 0) return;
            seen.Append(Encoding.ASCII.GetString(buffer, 0, n));
        }
    }

    public async ValueTask DisposeAsync()
    {
        _stop.Cancel();
        _listener.Stop();
        try { await _accepting.ConfigureAwait(false); } catch { /* shutting down */ }
        _stop.Dispose();
    }
}
