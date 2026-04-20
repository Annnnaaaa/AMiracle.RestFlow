using AMiracle.RestFlow.Auth;
using Microsoft.Extensions.DependencyInjection;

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
        var tokenHttpName = $"{builder.Name}::OAuthTokenEndpoint";
        services.AddHttpClient(tokenHttpName);

        services.AddSingleton<ClientCredentialsTokenProvider>(sp =>
        {
            var factory = sp.GetRequiredService<IHttpClientFactory>();
            return new ClientCredentialsTokenProvider(factory.CreateClient(tokenHttpName), opts);
        });

        services.AddTransient(sp =>
        {
            var provider = sp.GetRequiredService<ClientCredentialsTokenProvider>();
            return new AuthenticationHandler(provider);
        });

        builder.AddHttpMessageHandler<AuthenticationHandler>();
        return builder;
    }
}
