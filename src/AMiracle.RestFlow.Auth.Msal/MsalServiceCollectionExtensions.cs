using AMiracle.RestFlow.Auth;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AMiracle.RestFlow.Auth.Msal;

/// <summary>DI wiring for <see cref="MsalTokenProvider"/>.</summary>
public static class MsalServiceCollectionExtensions
{
    /// <summary>Attach an MSAL-backed <see cref="AuthenticationHandler"/> to the HTTP client pipeline.</summary>
    public static IHttpClientBuilder AddMsalClientCredentials(
        this IHttpClientBuilder builder,
        Action<MsalClientCredentialsOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);

        var opts = new MsalClientCredentialsOptions();
        configure(opts);

        // Keep MSAL's in-memory cache warm across requests — one provider per logical client,
        // keyed so that wiring a second client does not replace the first one's provider.
        var name = builder.Name;
        builder.Services.AddKeyedSingleton(name, (_, _) => new MsalTokenProvider(opts));
        builder.Services.TryAddSingleton(sp => sp.GetRequiredKeyedService<MsalTokenProvider>(name));

        builder.AddHttpMessageHandler(sp =>
            new AuthenticationHandler(sp.GetRequiredKeyedService<MsalTokenProvider>(name)));

        return builder;
    }
}
