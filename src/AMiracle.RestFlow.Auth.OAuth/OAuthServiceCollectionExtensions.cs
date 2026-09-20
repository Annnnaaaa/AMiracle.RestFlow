using AMiracle.RestFlow.Auth;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AMiracle.RestFlow.Auth.OAuth;

/// <summary>DI wiring for <see cref="ClientCredentialsTokenProvider"/>.</summary>
public static class OAuthServiceCollectionExtensions
{
    /// <summary>
    /// Attach an <see cref="AuthenticationHandler"/> backed by a <see cref="ClientCredentialsTokenProvider"/>.
    /// A dedicated <see cref="HttpClient"/> is created for the token endpoint via <see cref="IHttpClientFactory"/>.
    /// </summary>
    public static IHttpClientBuilder AddOAuthClientCredentials(
        this IHttpClientBuilder builder,
        Action<OAuthClientCredentialsOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);

        var opts = new OAuthClientCredentialsOptions();
        configure(opts);

        var services = builder.Services;
        var name = builder.Name;
        var tokenHttpName = $"{name}::OAuthTokenEndpoint";
        services.AddHttpClient(tokenHttpName);

        // Keyed by logical client: wiring a second client must not replace the first one's
        // provider (and with it, its token cache).
        services.AddKeyedSingleton<ClientCredentialsTokenProvider>(name, (sp, _) =>
        {
            var factory = sp.GetRequiredService<IHttpClientFactory>();
            return new ClientCredentialsTokenProvider(factory.CreateClient(tokenHttpName), opts);
        });
        services.TryAddSingleton(sp => sp.GetRequiredKeyedService<ClientCredentialsTokenProvider>(name));

        builder.AddHttpMessageHandler(sp =>
            new AuthenticationHandler(sp.GetRequiredKeyedService<ClientCredentialsTokenProvider>(name)));
        return builder;
    }
}
