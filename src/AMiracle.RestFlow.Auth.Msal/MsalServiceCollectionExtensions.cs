using AMiracle.RestFlow.Auth;
using Microsoft.Extensions.DependencyInjection;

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

        // Keep MSAL's in-memory cache warm across requests — one provider per logical client.
        builder.Services.AddSingleton(_ => new MsalTokenProvider(opts));
        builder.Services.AddTransient(sp => new AuthenticationHandler(sp.GetRequiredService<MsalTokenProvider>()));
        builder.AddHttpMessageHandler<AuthenticationHandler>();

        return builder;
    }
}
