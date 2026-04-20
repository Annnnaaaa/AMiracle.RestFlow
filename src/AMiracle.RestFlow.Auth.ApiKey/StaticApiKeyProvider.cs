namespace AMiracle.RestFlow.Auth.ApiKey;

/// <summary>Provider that always returns a fixed key. Useful for tests and long-lived credentials.</summary>
public sealed class StaticApiKeyProvider : IApiKeyProvider
{
    private readonly string _key;

    /// <summary>Create a provider wrapping <paramref name="key"/>.</summary>
    public StaticApiKeyProvider(string key)
    {
        _key = key ?? throw new ArgumentNullException(nameof(key));
    }

    /// <inheritdoc />
    public ValueTask<string> GetKeyAsync(CancellationToken cancellationToken = default) => new(_key);
}
