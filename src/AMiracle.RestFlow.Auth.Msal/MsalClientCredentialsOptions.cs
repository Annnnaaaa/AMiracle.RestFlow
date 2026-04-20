namespace AMiracle.RestFlow.Auth.Msal;

/// <summary>Configuration for <see cref="MsalTokenProvider"/> — Entra ID client-credentials flow.</summary>
public sealed class MsalClientCredentialsOptions
{
    /// <summary>Tenant id or <c>common</c>/<c>organizations</c>. Required.</summary>
    public string TenantId { get; set; } = string.Empty;

    /// <summary>Application (client) id registered in Entra. Required.</summary>
    public string ClientId { get; set; } = string.Empty;

    /// <summary>Client secret. Required unless a custom <see cref="ConfidentialClientApplicationFactory"/> is supplied.</summary>
    public string? ClientSecret { get; set; }

    /// <summary>
    /// Scopes to request. For client-credentials this is typically a single <c>{resource}/.default</c> entry.
    /// At least one scope is required.
    /// </summary>
    public IList<string> Scopes { get; } = new List<string>();

    /// <summary>Authentication scheme for outgoing requests. Defaults to <c>Bearer</c>.</summary>
    public string Scheme { get; set; } = "Bearer";

    /// <summary>Authority URL template. Defaults to the public cloud authority.</summary>
    public string Authority { get; set; } = "https://login.microsoftonline.com/{0}";

    /// <summary>
    /// Optional factory that returns the <see cref="Microsoft.Identity.Client.IConfidentialClientApplication"/>
    /// to use. When <c>null</c> the provider constructs one from the other options. Useful for tests and for
    /// callers that need certificate-based or managed-identity clients.
    /// </summary>
    public Func<Microsoft.Identity.Client.IConfidentialClientApplication>? ConfidentialClientApplicationFactory { get; set; }
}
