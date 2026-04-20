using System.Net;
using System.Net.Http.Headers;

namespace AMiracle.RestFlow.Auth;

/// <summary>
/// <see cref="DelegatingHandler"/> that attaches a bearer token from an <see cref="ITokenProvider"/>
/// to every outgoing request, and — on a single 401 response — invalidates the cached token and retries once.
/// </summary>
public sealed class AuthenticationHandler : DelegatingHandler
{
    private readonly ITokenProvider _tokens;

    /// <summary>Create a new handler wrapping <paramref name="tokens"/>.</summary>
    public AuthenticationHandler(ITokenProvider tokens)
    {
        _tokens = tokens ?? throw new ArgumentNullException(nameof(tokens));
    }

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        await AttachAsync(request, cancellationToken).ConfigureAwait(false);
        var response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);

        if (response.StatusCode != HttpStatusCode.Unauthorized)
            return response;

        // On 401 invalidate and retry once.
        await _tokens.InvalidateAsync(cancellationToken).ConfigureAwait(false);
        response.Dispose();

        await AttachAsync(request, cancellationToken).ConfigureAwait(false);
        return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }

    private async ValueTask AttachAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = await _tokens.GetTokenAsync(cancellationToken).ConfigureAwait(false);
        if (!string.IsNullOrEmpty(token))
            request.Headers.Authorization = new AuthenticationHeaderValue(_tokens.Scheme, token);
    }
}
