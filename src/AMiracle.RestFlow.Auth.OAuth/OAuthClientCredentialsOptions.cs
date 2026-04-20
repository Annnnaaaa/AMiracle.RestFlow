namespace AMiracle.RestFlow.Auth.OAuth;

/// <summary>Configuration for <see cref="ClientCredentialsTokenProvider"/>.</summary>
public sealed class OAuthClientCredentialsOptions
{
    /// <summary>Absolute URL of the OAuth2 token endpoint. Required.</summary>
    public string TokenEndpoint { get; set; } = string.Empty;

    /// <summary>OAuth2 <c>client_id</c>. Required.</summary>
    public string ClientId { get; set; } = string.Empty;

    /// <summary>OAuth2 <c>client_secret</c>. Required.</summary>
    public string ClientSecret { get; set; } = string.Empty;

    /// <summary>Optional space-separated <c>scope</c> value.</summary>
    public string? Scope { get; set; }

    /// <summary>Optional additional form fields posted to the token endpoint (e.g. <c>audience</c>, <c>resource</c>).</summary>
    public IDictionary<string, string> AdditionalParameters { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>
    /// How long before the token's <c>expires_in</c> value to pre-emptively refresh.
    /// Defaults to 60 seconds.
    /// </summary>
    public TimeSpan RefreshSkew { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>Authentication scheme used on outgoing requests. Defaults to <c>Bearer</c>.</summary>
    public string Scheme { get; set; } = "Bearer";
}
