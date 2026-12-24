using System.Net;
using System.Text;
using System.Text.Json;

namespace FdwReferenceSecretManagers.AzureKeyVault.Tests.Steps;

/// <summary>
/// Stands for Azure's sign-in service and one vault, behind the HTTP transport the Azure SDK is given. Nothing leaves the process.
/// </summary>
/// <remarks>It is the sign-in the SDK really makes: the vault asks for a token, the SDK posts the client secret for one and asks again.</remarks>
internal sealed class AzureStub(string tenantId) : HttpMessageHandler
{
    private const string Login = "login.microsoftonline.com";
    private const string Token = "stub-access-token";

    /// <summary>Gets the secrets the vault holds, by key.</summary>
    public Dictionary<string, string> Secrets { get; } = new(StringComparer.Ordinal);

    /// <summary>Gets or sets the error the sign-in service answers a token request with, or null for a token (FDW-8599).</summary>
    public string? TokenError { get; set; }

    /// <summary>Gets the client secret of each sign-in, in order.</summary>
    public List<string> ClientSecrets { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var uri = request.RequestUri ?? throw new InvalidOperationException("A request states its address.");
        if (!string.Equals(uri.Host, Login, StringComparison.OrdinalIgnoreCase))
            return Vault(request, uri);

        if (uri.AbsolutePath.Contains("/discovery/instance", StringComparison.Ordinal))
        {
            return Json($$"""
                {"tenant_discovery_endpoint":"https://{{Login}}/{{tenantId}}/v2.0/.well-known/openid-configuration",
                 "api-version":"1.1",
                 "metadata":[{"preferred_network":"{{Login}}","preferred_cache":"{{Login}}","aliases":["{{Login}}"]}]}
                """);
        }

        if (uri.AbsolutePath.Contains("/.well-known/openid-configuration", StringComparison.Ordinal))
        {
            return Json($$"""
                {"authorization_endpoint":"https://{{Login}}/{{tenantId}}/oauth2/v2.0/authorize",
                 "token_endpoint":"https://{{Login}}/{{tenantId}}/oauth2/v2.0/token",
                 "issuer":"https://{{Login}}/{{tenantId}}/v2.0"}
                """);
        }

        var content = request.Content ?? throw new InvalidOperationException($"Unexpected sign-in request: {request.Method} {uri.AbsolutePath}");
        var form = await content.ReadAsStringAsync(cancellationToken);
        foreach (var pair in form.Split('&'))
        {
            var parts = pair.Split('=', 2);
            if (parts.Length == 2 && string.Equals(parts[0], "client_secret", StringComparison.Ordinal))
                ClientSecrets.Add(WebUtility.UrlDecode(parts[1]));
        }

        if (TokenError is { } error)
        {
            return new HttpResponseMessage(HttpStatusCode.Unauthorized)
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["error"] = "invalid_client",
                        ["error_description"] = error,
                        ["error_codes"] = new[] { 7000222 },
                    }),
                    Encoding.UTF8,
                    "application/json"),
            };
        }

        return Json($$"""{"token_type":"Bearer","expires_in":3599,"ext_expires_in":3599,"access_token":"{{Token}}"}""");
    }

    private HttpResponseMessage Vault(HttpRequestMessage request, Uri uri)
    {
        if (!string.Equals(request.Headers.Authorization?.Parameter, Token, StringComparison.Ordinal))
        {
            var challenge = new HttpResponseMessage(HttpStatusCode.Unauthorized) { Content = new StringContent(string.Empty) };
            challenge.Headers.TryAddWithoutValidation(
                "WWW-Authenticate", $"Bearer authorization=\"https://{Login}/{tenantId}\", resource=\"https://vault.azure.net\"");
            return challenge;
        }

        var key = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries)[1];
        return Secrets.TryGetValue(key, out var value)
            ? Json($$"""{"value":"{{value}}","id":"https://{{uri.Host}}/secrets/{{key}}/1","attributes":{"enabled":true} }""")
            : new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent(string.Empty) };
    }

    private static HttpResponseMessage Json(string body)
        => new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
}
