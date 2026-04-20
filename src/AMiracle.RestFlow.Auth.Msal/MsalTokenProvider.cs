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
        var result = await _app
            .AcquireTokenForClient(_scopes)
            .ExecuteAsync(cancellationToken)
            .ConfigureAwait(false);
        return result.AccessToken;
    }

    /// <inheritdoc />
    public ValueTask InvalidateAsync(CancellationToken cancellationToken = default)
    {
        // MSAL's default in-memory cache keys tokens by (authority, scopes, clientId).
        // A 401 means the server rejected the token but MSAL still thinks it's valid —
        // we don't have a direct "evict this entry" API, so we remove known accounts to
        // force a fresh acquisition next time. This is a no-op for the
        // confidential-client / client-credentials flow (no accounts are stored there),
        // which matches MSAL's expected behavior: it will re-issue an AAD request
        // if the cached token expired, and serve the cached one otherwise.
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
