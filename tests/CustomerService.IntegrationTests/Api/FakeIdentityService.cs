using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CustomerService.IntegrationTests.Api;

/// <summary>
/// Stands in for insurance-identity-service. It signs users in (<see cref="SignIn"/>) and answers the API's
/// token introspection calls (<c>POST /connect/introspect</c>, RFC 7662) the way the real service does:
/// only for the registered client, <c>active: true</c> with the user's claims for a live token, and
/// <c>active: false</c> for anything else. Plugged in as the API's introspection backchannel.
/// </summary>
internal sealed class FakeIdentityService : HttpMessageHandler
{
    public const string Authority = "http://identity.test";
    public const string ClientId = "customer-service";
    public const string ClientSecret = "test-client-secret";

    public static readonly string[] AllCustomerPermissions =
        ["customer:read", "customer:create", "customer:update", "customer:deactivate"];

    private readonly ConcurrentDictionary<string, SignedInUser> _liveTokens = new();
    private int _introspectionCount;

    /// <summary>How many introspection calls the API made.</summary>
    public int IntrospectionCount => _introspectionCount;

    /// <summary>When true, Identity is down: every call fails at the network level.</summary>
    public bool Unreachable { get; set; }

    /// <summary>Signs a user of <paramref name="tenantId"/> in and returns their access token.</summary>
    public string SignIn(Guid tenantId, params string[] permissions)
    {
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        _liveTokens[token] = new SignedInUser(Guid.NewGuid(), tenantId, permissions);
        return token;
    }

    /// <summary>Logs the token's session out: Identity reports it inactive from now on.</summary>
    public void SignOut(string token) => _liveTokens.TryRemove(token, out _);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (Unreachable)
        {
            throw new HttpRequestException("Connection refused (identity.test)");
        }

        if (request.Method != HttpMethod.Post || request.RequestUri!.AbsolutePath != "/connect/introspect")
        {
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        Interlocked.Increment(ref _introspectionCount);

        var form = (await request.Content!.ReadAsStringAsync(cancellationToken))
            .Split('&')
            .Select(pair => pair.Split('=', 2))
            .Where(pair => pair.Length == 2)
            .ToDictionary(pair => pair[0], pair => Uri.UnescapeDataString(pair[1].Replace('+', ' ')));

        if (!IsRegisteredClient(request.Headers.Authorization, form))
        {
            return Json(HttpStatusCode.Unauthorized, new { error = "invalid_client" });
        }

        if (!form.TryGetValue("token", out var token) || !_liveTokens.TryGetValue(token, out var user))
        {
            return Json(HttpStatusCode.OK, new { active = false });
        }

        return Json(HttpStatusCode.OK, new
        {
            active = true,
            token_type = "Bearer",
            sub = user.UserId,
            tenant_id = user.TenantId,
            role = new[] { "TENANT_ADMIN" },
            permission = user.Permissions,
            exp = DateTimeOffset.UtcNow.AddMinutes(15).ToUnixTimeSeconds(),
        });
    }

    /// <summary>Client credentials as HTTP Basic (client_secret_basic) or form fields (client_secret_post), like Identity.</summary>
    private static bool IsRegisteredClient(AuthenticationHeaderValue? header, Dictionary<string, string> form)
    {
        string? id, secret;
        if (header is { Scheme: "Basic", Parameter: { } encoded })
        {
            var credentials = Encoding.UTF8.GetString(Convert.FromBase64String(encoded)).Split(':', 2);
            (id, secret) = credentials.Length == 2
                ? (Uri.UnescapeDataString(credentials[0]), Uri.UnescapeDataString(credentials[1]))
                : (null, null);
        }
        else
        {
            id = form.GetValueOrDefault("client_id");
            secret = form.GetValueOrDefault("client_secret");
        }

        return id == ClientId && secret == ClientSecret;
    }

    private static HttpResponseMessage Json(HttpStatusCode status, object body) =>
        new(status) { Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") };

    private sealed record SignedInUser(Guid UserId, Guid TenantId, string[] Permissions);
}
