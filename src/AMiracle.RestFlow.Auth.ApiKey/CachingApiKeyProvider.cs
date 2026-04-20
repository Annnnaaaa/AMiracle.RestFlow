namespace AMiracle.RestFlow.Auth.ApiKey;

/// <summary>
/// Provider that wraps an inner <see cref="IApiKeyProvider"/> with a time-based cache.
/// The inner provider is only invoked when the cached value is absent or older than <c>TimeToLive</c>.
/// </summary>
public sealed class CachingApiKeyProvider : IApiKeyProvider
{
    private readonly IApiKeyProvider _inner;
    private readonly TimeSpan _ttl;
    private readonly TimeProvider _time;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private string? _cached;
    private DateTimeOffset _expires;

    /// <summary>Create a caching wrapper over <paramref name="inner"/> with the supplied <paramref name="ttl"/>.</summary>
    public CachingApiKeyProvider(IApiKeyProvider inner, TimeSpan ttl, TimeProvider? timeProvider = null)
    {
        if (inner is null) throw new ArgumentNullException(nameof(inner));
        if (ttl <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(ttl), "TTL must be positive.");
        _inner = inner;
        _ttl = ttl;
        _time = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public async ValueTask<string> GetKeyAsync(CancellationToken cancellationToken = default)
    {
        var now = _time.GetUtcNow();
        if (_cached is not null && now < _expires)
            return _cached;

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            now = _time.GetUtcNow();
            if (_cached is not null && now < _expires)
                return _cached;

            var fresh = await _inner.GetKeyAsync(cancellationToken).ConfigureAwait(false);
            _cached = fresh;
            _expires = now.Add(_ttl);
            return fresh;
        }
        finally
        {
            _gate.Release();
        }
    }
}
