using System.Diagnostics.CodeAnalysis;
using AMiracle.RestFlow.Auth;
using Microsoft.Extensions.DependencyInjection;

namespace AMiracle.RestFlow.DependencyInjection;

/// <summary>
/// DI extension methods that wire a <see cref="RestClient"/> up to
/// <see cref="IHttpClientFactory"/> with a strongly-named logical client.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Register a named <see cref="RestClient"/> resolvable via
    /// <c>IServiceProvider.GetRequiredService&lt;RestClient&gt;()</c> when only one is registered,
    /// or via keyed services when multiple are needed.
    /// </summary>
    public static IHttpClientBuilder AddRestFlow(
        this IServiceCollection services,
        string name,
        Action<RestClientOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(configure);

        // Store the options snapshot for this client so later resolution can build it.
        var options = new RestClientOptions();
        configure(options);

        services.AddKeyedSingleton(name, options);

        var builder = services.AddHttpClient(name, http =>
        {
            if (!string.IsNullOrWhiteSpace(options.BaseAddress))
                http.BaseAddress = new Uri(options.BaseAddress, UriKind.Absolute);
        });

        services.AddKeyedTransient<RestClient>(name, (sp, key) =>
        {
            var factory = sp.GetRequiredService<IHttpClientFactory>();
            var opts = sp.GetRequiredKeyedService<RestClientOptions>(key);
            return new RestClient(factory.CreateClient((string)key!), opts);
        });

        // Convenience: if this is the first (or only) registration, also resolve by type.
        services.AddTransient(sp => sp.GetRequiredKeyedService<RestClient>(name));

        return builder;
    }

    /// <summary>
    /// Attach an <see cref="AuthenticationHandler"/> backed by <typeparamref name="TProvider"/>
    /// to the <see cref="HttpClient"/> pipeline for this logical client.
    /// </summary>
    public static IHttpClientBuilder AddTokenProvider<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TProvider>(this IHttpClientBuilder builder)
        where TProvider : class, ITokenProvider
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddTransient<TProvider>();
        builder.Services.AddTransient(sp => new AuthenticationHandler(sp.GetRequiredService<TProvider>()));
        builder.AddHttpMessageHandler<AuthenticationHandler>();
        return builder;
    }
}
