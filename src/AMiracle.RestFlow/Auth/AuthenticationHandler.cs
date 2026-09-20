using System.Net;
using System.Net.Http.Headers;

namespace AMiracle.RestFlow.Auth;

/// <summary>
/// <see cref="DelegatingHandler"/> that attaches a bearer token from an <see cref="ITokenProvider"/>
/// to every outgoing request, and — on a single 401 response — invalidates the cached token and retries once.
/// </summary>
/// <remarks>
/// The retry only happens when it can actually change the outcome: the request body must be
/// replayable (see <see cref="MaxRetryBufferSize"/>) and the token acquired after invalidation must
/// differ from the one the server just rejected. A provider that hands back the same token — bad
/// credentials, or one with nothing to invalidate — costs one request, not two.
/// </remarks>
public sealed class AuthenticationHandler : DelegatingHandler
{
    private readonly ITokenProvider _tokens;

    /// <summary>Create a new handler wrapping <paramref name="tokens"/>.</summary>
    /// <param name="tokens">Source of access tokens.</param>
    /// <param name="maxRetryBufferSize">
    /// Largest request body, in bytes, buffered so that a 401 can be retried. Defaults to 1 MiB.
    /// </param>
    public AuthenticationHandler(ITokenProvider tokens, int maxRetryBufferSize = DefaultMaxRetryBufferSize)
    {
        _tokens = tokens ?? throw new ArgumentNullException(nameof(tokens));
        MaxRetryBufferSize = maxRetryBufferSize;
    }

    /// <summary>Default value of <see cref="MaxRetryBufferSize"/>: 1 MiB.</summary>
    public const int DefaultMaxRetryBufferSize = 1024 * 1024;

    /// <summary>
    /// Largest request body, in bytes, buffered in memory so a 401 can be retried. A one-shot body
    /// (a <see cref="StreamContent"/> upload, say) is read as it is sent, so replaying the original
    /// message would put an empty body on the wire. Bodies over this size are sent unbuffered and
    /// their 401s are surfaced rather than retried; <c>0</c> disables buffering entirely.
    /// </summary>
    public int MaxRetryBufferSize { get; }

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        bool replayable = await EnsureReplayableAsync(request, cancellationToken).ConfigureAwait(false);

        var token = await AttachAsync(request, cancellationToken).ConfigureAwait(false);
        var response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);

        if (response.StatusCode != HttpStatusCode.Unauthorized)
            return response;

        // Invalidate even when we cannot retry, so the *next* request starts from a fresh token.
        await _tokens.InvalidateAsync(cancellationToken).ConfigureAwait(false);

        if (!replayable)
            return response;

        var refreshed = await AttachAsync(request, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrEmpty(refreshed) || string.Equals(refreshed, token, StringComparison.Ordinal))
            return response;

        response.Dispose();
        return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Attach the current token, returning it so a retry can tell whether it changed.</summary>
    private async ValueTask<string> AttachAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = await _tokens.GetTokenAsync(cancellationToken).ConfigureAwait(false);
        // An empty token leaves any caller-set Authorization header alone.
        if (!string.IsNullOrEmpty(token))
            request.Headers.Authorization = new AuthenticationHeaderValue(_tokens.Scheme, token);
        return token;
    }

    /// <summary>
    /// Make sure the request body survives a second send, reporting whether a retry is possible.
    /// </summary>
    private async ValueTask<bool> EnsureReplayableAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var content = request.Content;
        if (content is null) return true;

        // ByteArrayContent (and StringContent / FormUrlEncodedContent, which derive from it) writes
        // the same buffer every time it is serialized — this is what our JSON bodies are.
        if (content is ByteArrayContent) return true;

        if (MaxRetryBufferSize <= 0) return false;

        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            // net8.0 has no cancellable overload; the read is bounded by MaxRetryBufferSize.
            await content.LoadIntoBufferAsync(MaxRetryBufferSize).ConfigureAwait(false);
            return true;
        }
        catch (HttpRequestException)
        {
            // Body is larger than the buffer cap: send it, but do not pretend we can replay it.
            return false;
        }
    }
}
