namespace AMiracle.RestFlow.Auth.ApiKey;

/// <summary>
/// Supplies the current API-key value. Implementations may rotate the key,
/// load it from a vault, or return a fixed constant.
/// </summary>
public interface IApiKeyProvider
{
    /// <summary>Return the current key value (without any scheme prefix).</summary>
    ValueTask<string> GetKeyAsync(CancellationToken cancellationToken = default);
}
