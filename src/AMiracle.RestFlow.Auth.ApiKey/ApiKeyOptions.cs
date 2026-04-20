namespace AMiracle.RestFlow.Auth.ApiKey;

/// <summary>Configuration for <see cref="ApiKeyHandler"/>.</summary>
public sealed class ApiKeyOptions
{
    /// <summary>Header or query-parameter name (e.g. <c>X-Api-Key</c> or <c>api_key</c>). Required.</summary>
    public string Name { get; set; } = "X-Api-Key";

    /// <summary>Where the key is written. Defaults to header.</summary>
    public ApiKeyPlacement Placement { get; set; } = ApiKeyPlacement.Header;

    /// <summary>
    /// Optional scheme prefix (header-only). When set, the value is written as
    /// <c>{Scheme} {key}</c>; when <c>null</c> the raw key is written.
    /// </summary>
    public string? Scheme { get; set; }
}
