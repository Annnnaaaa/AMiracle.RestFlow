namespace AMiracle.RestFlow.Auth;

/// <summary>
/// Supplies the bearer token (or any scheme value) for outgoing requests.
/// Implementations are responsible for caching and refreshing; the
/// <see cref="AuthenticationHandler"/> simply consumes what this returns.
/// </summary>
public interface ITokenProvider
{
    /// <summary>The authentication scheme name. Defaults to <c>Bearer</c>.</summary>
    string Scheme => "Bearer";

    /// <summary>
    /// Return a fresh token value (without the scheme prefix).
    /// Implementations may perform network I/O; callers must pass the cancellation token.
    /// </summary>
    ValueTask<string> GetTokenAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Hint that the currently cached token is no longer valid.
    /// Called by <see cref="AuthenticationHandler"/> after a <c>401</c>.
    /// </summary>
    ValueTask InvalidateAsync(CancellationToken cancellationToken = default) => default;
}
