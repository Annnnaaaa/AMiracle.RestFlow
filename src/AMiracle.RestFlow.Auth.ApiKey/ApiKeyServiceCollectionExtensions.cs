using Microsoft.Extensions.DependencyInjection;

namespace AMiracle.RestFlow.Auth.ApiKey;

/// <summary>DI wiring for <see cref="ApiKeyHandler"/>.</summary>
public static class ApiKeyServiceCollectionExtensions
{
    /// <summary>Attach an <see cref="ApiKeyHandler"/> with a static key.</summary>
    public static IHttpClientBuilder AddApiKey(
        this IHttpClientBuilder builder,
        string key,
        Action<ApiKeyOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrEmpty(key);

        return builder.AddApiKey(new StaticApiKeyProvider(key), configure);
    }

    /// <summary>Attach an <see cref="ApiKeyHandler"/> with a caller-supplied provider instance.</summary>
    public static IHttpClientBuilder AddApiKey(
        this IHttpClientBuilder builder,
        IApiKeyProvider provider,
        Action<ApiKeyOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(provider);

        var opts = new ApiKeyOptions();
        configure?.Invoke(opts);

        // Built from a factory rather than registered by type: a by-type registration is shared,
        // so wiring a second client would give both clients the last client's key.
        builder.AddHttpMessageHandler(_ => new ApiKeyHandler(provider, opts));
        return builder;
    }
}
