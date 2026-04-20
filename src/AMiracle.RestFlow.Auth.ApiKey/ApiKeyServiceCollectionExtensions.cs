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

        builder.Services.AddTransient(_ => new ApiKeyHandler(provider, opts));
        builder.AddHttpMessageHandler<ApiKeyHandler>();
        return builder;
    }
}
