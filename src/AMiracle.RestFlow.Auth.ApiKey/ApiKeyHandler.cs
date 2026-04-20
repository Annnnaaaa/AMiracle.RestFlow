namespace AMiracle.RestFlow.Auth.ApiKey;

/// <summary>
/// <see cref="DelegatingHandler"/> that attaches an API key — sourced from an
/// <see cref="IApiKeyProvider"/> — to every outgoing request.
/// Placement and name come from <see cref="ApiKeyOptions"/>.
/// </summary>
public sealed class ApiKeyHandler : DelegatingHandler
{
    private readonly IApiKeyProvider _provider;
    private readonly ApiKeyOptions _options;

    /// <summary>Create a handler bound to <paramref name="provider"/> and <paramref name="options"/>.</summary>
    public ApiKeyHandler(IApiKeyProvider provider, ApiKeyOptions options)
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        if (string.IsNullOrWhiteSpace(_options.Name))
            throw new ArgumentException("ApiKeyOptions.Name is required.", nameof(options));
    }

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var key = await _provider.GetKeyAsync(cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrEmpty(key))
            return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);

        switch (_options.Placement)
        {
            case ApiKeyPlacement.Header:
                WriteHeader(request, key);
                break;
            case ApiKeyPlacement.Query:
                request.RequestUri = AppendQuery(request.RequestUri, _options.Name, key);
                break;
            default:
                throw new InvalidOperationException($"Unknown placement '{_options.Placement}'.");
        }

        return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }

    private void WriteHeader(HttpRequestMessage request, string key)
    {
        var value = string.IsNullOrEmpty(_options.Scheme) ? key : $"{_options.Scheme} {key}";
        request.Headers.Remove(_options.Name);
        request.Headers.TryAddWithoutValidation(_options.Name, value);
    }

    private static Uri? AppendQuery(Uri? uri, string name, string value)
    {
        if (uri is null) return null;
        var encodedName = Uri.EscapeDataString(name);
        var encodedValue = Uri.EscapeDataString(value);
        var pair = $"{encodedName}={encodedValue}";

        if (uri.IsAbsoluteUri)
        {
            var builder = new UriBuilder(uri);
            builder.Query = string.IsNullOrEmpty(builder.Query)
                ? pair
                : builder.Query.TrimStart('?') + "&" + pair;
            return builder.Uri;
        }

        // Relative URI — operate on the raw string.
        var raw = uri.OriginalString;
        var sep = raw.Contains('?', StringComparison.Ordinal) ? "&" : "?";
        return new Uri(raw + sep + pair, UriKind.Relative);
    }
}
