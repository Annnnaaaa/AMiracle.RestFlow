namespace AMiracle.RestFlow.Auth.ApiKey;

/// <summary>
/// Provider that delegates to a user-supplied async callback. The callback is invoked on every
/// request; implement your own caching/throttling inside it if required (see
/// <see cref="CachingApiKeyProvider"/> for a time-based cache).
/// </summary>
public sealed class RotatingApiKeyProvider : IApiKeyProvider
{
    private readonly Func<CancellationToken, ValueTask<string>> _factory;

    /// <summary>Create a provider backed by <paramref name="factory"/>.</summary>
    public RotatingApiKeyProvider(Func<CancellationToken, ValueTask<string>> factory)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
    }

    /// <inheritdoc />
    public ValueTask<string> GetKeyAsync(CancellationToken cancellationToken = default)
        => _factory(cancellationToken);
}
