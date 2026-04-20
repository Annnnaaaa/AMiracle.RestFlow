namespace AMiracle.RestFlow.Auth.ApiKey;

/// <summary>Where in the HTTP request the API key should be written.</summary>
public enum ApiKeyPlacement
{
    /// <summary>Inject as an HTTP request header.</summary>
    Header,

    /// <summary>Inject as a URL query-string parameter.</summary>
    Query,
}
