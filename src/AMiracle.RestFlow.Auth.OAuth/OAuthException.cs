namespace AMiracle.RestFlow.Auth.OAuth;

/// <summary>Thrown when a token endpoint returns a non-success response or an unparseable body.</summary>
public sealed class OAuthException : Exception
{
    /// <summary>OAuth2 error code from the <c>error</c> field (RFC 6749 §5.2), if the server sent one.</summary>
    public string? Error { get; }

    /// <summary>Human-readable description from the <c>error_description</c> field, if present.</summary>
    public string? ErrorDescription { get; }

    /// <summary>HTTP status code from the token endpoint response.</summary>
    public int? StatusCode { get; }

    /// <summary>Create a new instance.</summary>
    public OAuthException(string message, string? error = null, string? description = null, int? status = null, Exception? inner = null)
        : base(message, inner)
    {
        Error = error;
        ErrorDescription = description;
        StatusCode = status;
    }
}
