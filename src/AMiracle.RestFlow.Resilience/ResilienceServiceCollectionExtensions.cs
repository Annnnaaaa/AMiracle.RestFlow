using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;

namespace AMiracle.RestFlow.Resilience;

/// <summary>
/// Wires the standard <see cref="Microsoft.Extensions.Http.Resilience"/> pipeline into an
/// <see cref="IHttpClientBuilder"/>. Defaults mirror Microsoft's
/// <c>AddStandardResilienceHandler</c> (retry + rate limiter + circuit breaker + timeouts);
/// callers can override any stage via the <c>configure</c> overload.
/// </summary>
public static class ResilienceServiceCollectionExtensions
{
    /// <summary>Attach the standard resilience pipeline.</summary>
    public static IHttpClientBuilder AddRestFlowResilience(this IHttpClientBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.AddStandardResilienceHandler();
        return builder;
    }

    /// <summary>Attach the standard resilience pipeline, exposing its options for customization.</summary>
    public static IHttpClientBuilder AddRestFlowResilience(
        this IHttpClientBuilder builder,
        Action<HttpStandardResilienceOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);
        builder.AddStandardResilienceHandler().Configure(configure);
        return builder;
    }
}
