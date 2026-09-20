using System.Net.Http.Headers;
using System.Text.Json;
using AMiracle.RestFlow.Auth;

namespace AMiracle.RestFlow.Auth.OAuth;

/// <summary>
/// <see cref="ITokenProvider"/> that acquires and refreshes access tokens via the OAuth2
/// client-credentials flow (RFC 6749 §4.4). Tokens are cached in-memory and returned until the
/// configured refresh-skew window; <see cref="InvalidateAsync"/> (called on <c>401</c>) drops the cache.
/// </summary>
/// <remarks>
/// Concurrency: a single pending refresh is coalesced via a <see cref="SemaphoreSlim"/>; callers
/// racing on an expiring token see at most one token-endpoint request.
/// </remarks>
public sealed class ClientCredentialsTokenProvider : ITokenProvider, IDisposable
{
    private readonly HttpClient _http;
    private readonly OAuthClientCredentialsOptions _options;
    private readonly TimeProvider _time;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private string? _cachedToken;
    private DateTimeOffset _expires;

    /// <summary>Create a provider. <paramref name="http"/> is used to call the token endpoint.</summary>
    public ClientCredentialsTokenProvider(HttpClient http, OAuthClientCredentialsOptions options, TimeProvider? timeProvider = null)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _time = timeProvider ?? TimeProvider.System;

        if (string.IsNullOrWhiteSpace(_options.TokenEndpoint))
            throw new ArgumentException("TokenEndpoint is required.", nameof(options));
        if (string.IsNullOrWhiteSpace(_options.ClientId))
            throw new ArgumentException("ClientId is required.", nameof(options));
        if (string.IsNullOrWhiteSpace(_options.ClientSecret))
            throw new ArgumentException("ClientSecret is required.", nameof(options));
    }

    /// <inheritdoc />
    public string Scheme => _options.Scheme;

    /// <inheritdoc />
    public async ValueTask<string> GetTokenAsync(CancellationToken cancellationToken = default)
    {
        if (_cachedToken is not null && _time.GetUtcNow() < _expires)
            return _cachedToken;

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_cachedToken is not null && _time.GetUtcNow() < _expires)
                return _cachedToken;

            var (token, lifetime) = await FetchAsync(cancellationToken).ConfigureAwait(false);
            _cachedToken = token;
            _expires = _time.GetUtcNow().Add(CacheWindow(lifetime));
            return token;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async ValueTask InvalidateAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _cachedToken = null;
            _expires = default;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// How long a freshly fetched token may be served from cache.
    /// Subtracting the skew from a short-lived token can land the expiry in the past — a token with
    /// <c>expires_in</c> at or below <see cref="OAuthClientCredentialsOptions.RefreshSkew"/> (60s by
    /// default) would be born expired and every single request would hit the token endpoint. Never
    /// give back less than half the lifetime.
    /// </summary>
    private TimeSpan CacheWindow(TimeSpan lifetime)
    {
        var afterSkew = lifetime - _options.RefreshSkew;
        var half = lifetime / 2;
        return afterSkew > half ? afterSkew : half;
    }

    private async Task<(string Token, TimeSpan Lifetime)> FetchAsync(CancellationToken cancellationToken)
    {
        using var form = BuildForm();
        using var request = new HttpRequestMessage(HttpMethod.Post, _options.TokenEndpoint) { Content = form };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
            throw BuildError(response, body);

        OAuthTokenResponse? payload;
        try
        {
            payload = JsonSerializer.Deserialize(body, OAuthJsonContext.Default.OAuthTokenResponse);
        }
        catch (JsonException ex)
        {
            throw new OAuthException("Token endpoint returned a response that was not valid JSON.", status: (int)response.StatusCode, inner: ex);
        }

        if (payload is null || string.IsNullOrEmpty(payload.AccessToken))
            throw new OAuthException("Token endpoint response did not include an access_token.", status: (int)response.StatusCode);

        var lifetime = payload.ExpiresIn is > 0
            ? TimeSpan.FromSeconds(payload.ExpiresIn.Value)
            : TimeSpan.FromHours(1);

        return (payload.AccessToken, lifetime);
    }

    private FormUrlEncodedContent BuildForm()
    {
        var fields = new List<KeyValuePair<string, string>>(4 + _options.AdditionalParameters.Count)
        {
            new("grant_type", "client_credentials"),
            new("client_id", _options.ClientId),
            new("client_secret", _options.ClientSecret),
        };
        if (!string.IsNullOrWhiteSpace(_options.Scope))
            fields.Add(new("scope", _options.Scope));
        foreach (var kvp in _options.AdditionalParameters)
            fields.Add(new(kvp.Key, kvp.Value));

        return new FormUrlEncodedContent(fields);
    }

    private static OAuthException BuildError(HttpResponseMessage response, string body)
    {
        OAuthErrorResponse? err = null;
        try
        {
            if (!string.IsNullOrWhiteSpace(body))
                err = JsonSerializer.Deserialize(body, OAuthJsonContext.Default.OAuthErrorResponse);
        }
        catch (JsonException) { /* body may not be JSON */ }

        var message = err?.ErrorDescription
            ?? err?.Error
            ?? $"Token endpoint returned {(int)response.StatusCode} {response.StatusCode}.";
        return new OAuthException(message, err?.Error, err?.ErrorDescription, (int)response.StatusCode);
    }

    /// <summary>Dispose the internal concurrency primitive.</summary>
    public void Dispose() => _gate.Dispose();
}
