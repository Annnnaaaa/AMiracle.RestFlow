using AMiracle.RestFlow.Auth;
using Microsoft.Identity.Client;

namespace AMiracle.RestFlow.Auth.Msal;

/// <summary>
/// <see cref="ITokenProvider"/> backed by MSAL.NET's
/// <see cref="IConfidentialClientApplication"/>. Uses MSAL's built-in in-memory token cache:
/// <c>AcquireTokenForClient</c> is called on every request, and MSAL returns a cached token
/// until the lifetime window closes — so no extra caching layer is required here.
/// </summary>
public sealed class MsalTokenProvider : ITokenProvider
{
    private readonly IConfidentialClientApplication _app;
    private readonly IReadOnlyList<string> _scopes;
    private readonly string _scheme;

    /// <summary>1 when the next acquisition must bypass MSAL's cache (set by <see cref="InvalidateAsync"/>).</summary>
    private int _forceRefresh;

    /// <summary>Create a provider. Either <paramref name="options"/> must include credentials or a factory.</summary>
    public MsalTokenProvider(MsalClientCredentialsOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.Scopes.Count == 0) throw new ArgumentException("At least one scope is required.", nameof(options));

        _scopes = options.Scopes.ToArray();
        _scheme = options.Scheme ?? "Bearer";
        _app = options.ConfidentialClientApplicationFactory is not null
            ? options.ConfidentialClientApplicationFactory()
            : BuildApp(options);
    }

    /// <summary>Test seam: construct a provider around a pre-built <see cref="IConfidentialClientApplication"/>.</summary>
    public MsalTokenProvider(IConfidentialClientApplication app, IEnumerable<string> scopes, string scheme = "Bearer")
    {
        _app = app ?? throw new ArgumentNullException(nameof(app));
        _scopes = scopes?.ToArray() ?? throw new ArgumentNullException(nameof(scopes));
        if (_scopes.Count == 0) throw new ArgumentException("At least one scope is required.", nameof(scopes));
        _scheme = scheme ?? "Bearer";
    }

    /// <inheritdoc />
    public string Scheme => _scheme;

    /// <inheritdoc />
    public async ValueTask<string> GetTokenAsync(CancellationToken cancellationToken = default)
    {
        // Consume the pending force-refresh (if any) so the retry after a 401 gets a new token
        // and subsequent calls go back to using MSAL's cache.
        bool forceRefresh = Interlocked.Exchange(ref _forceRefresh, 0) == 1;

        var result = await _app
            .AcquireTokenForClient(_scopes)
            .WithForceRefresh(forceRefresh)
            .ExecuteAsync(cancellationToken)
            .ConfigureAwait(false);
        return result.AccessToken;
    }

    /// <inheritdoc />
    public ValueTask InvalidateAsync(CancellationToken cancellationToken = default)
    {
        // MSAL's in-memory cache keys tokens by (authority, scopes, clientId) and has no
        // "evict this entry" API; for the client-credentials flow there is no account to
        // remove either. A 401 means the server rejected a token MSAL still considers valid,
        // so the only way to make the retry meaningful is to bypass the cache on the next
        // acquisition — otherwise we would re-send the token that was just rejected.
        Interlocked.Exchange(ref _forceRefresh, 1);
        return default;
    }

    private static IConfidentialClientApplication BuildApp(MsalClientCredentialsOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.TenantId))
            throw new ArgumentException("TenantId is required.", nameof(options));
        if (string.IsNullOrWhiteSpace(options.ClientId))
            throw new ArgumentException("ClientId is required.", nameof(options));
        if (string.IsNullOrWhiteSpace(options.ClientSecret))
            throw new ArgumentException("ClientSecret is required (or supply ConfidentialClientApplicationFactory).", nameof(options));

        var authority = string.Format(System.Globalization.CultureInfo.InvariantCulture, options.Authority, options.TenantId);
        return ConfidentialClientApplicationBuilder
            .Create(options.ClientId)
            .WithClientSecret(options.ClientSecret)
            .WithAuthority(new Uri(authority))
            .Build();
    }
}
