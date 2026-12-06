using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.IdentityModel.Tokens;

namespace CustomerService.IntegrationTests.Api;

/// <summary>
/// Stands in for the Identity service's discovery endpoints. Plugged in as the JWT handler's backchannel, so the
/// API goes through its real flow: it fetches <c>/.well-known/openid-configuration</c>, then the <c>jwks_uri</c>,
/// and verifies tokens with the published key.
/// </summary>
internal sealed class FakeIdentityService : HttpMessageHandler
{
    public const string Authority = "http://identity.test";

    private int _requestCount;

    /// <summary>How many discovery/JWKS requests the API made.</summary>
    public int RequestCount => _requestCount;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _requestCount);
        var path = request.RequestUri!.AbsolutePath;
        var root = request.RequestUri.GetLeftPart(UriPartial.Authority);

        object? body = path switch
        {
            "/.well-known/openid-configuration" => new
            {
                issuer = TestTokens.Issuer,
                jwks_uri = $"{root}/.well-known/jwks.json",
                id_token_signing_alg_values_supported = new[] { SecurityAlgorithms.RsaSha256 },
            },
            "/.well-known/jwks.json" => Jwks(),
            _ => null,
        };

        var response = body is null
            ? new HttpResponseMessage(HttpStatusCode.NotFound)
            : new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"),
            };
        return Task.FromResult(response);
    }

    private static object Jwks()
    {
        var parameters = TestTokens.SigningKey.Rsa.ExportParameters(includePrivateParameters: false);
        return new
        {
            keys = new[]
            {
                new
                {
                    kty = "RSA",
                    use = "sig",
                    alg = SecurityAlgorithms.RsaSha256,
                    kid = TestTokens.SigningKey.KeyId,
                    n = Base64UrlEncoder.Encode(parameters.Modulus),
                    e = Base64UrlEncoder.Encode(parameters.Exponent),
                },
            },
        };
    }
}
