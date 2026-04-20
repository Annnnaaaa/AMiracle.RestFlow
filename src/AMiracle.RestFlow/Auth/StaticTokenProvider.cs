namespace AMiracle.RestFlow.Auth;

/// <summary>
/// Trivial <see cref="ITokenProvider"/> that returns a fixed token value.
/// Useful for tests and for integrations with static PATs.
/// </summary>
public sealed class StaticTokenProvider(string token, string scheme = "Bearer") : ITokenProvider
{
    private readonly string _token = token ?? throw new ArgumentNullException(nameof(token));

    /// <inheritdoc />
    public string Scheme { get; } = scheme ?? "Bearer";

    /// <inheritdoc />
    public ValueTask<string> GetTokenAsync(CancellationToken cancellationToken = default)
        => new(_token);
}
