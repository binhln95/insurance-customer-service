using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace CustomerService.IntegrationTests.Api;

internal sealed class GraphQLClient(HttpClient http, string? accessToken = null)
{
    public async Task<GraphQLResult> SendAsync(string query, object? variables = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/graphql")
        {
            Content = JsonContent.Create(new { query, variables }),
        };
        if (accessToken is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        using var response = await http.SendAsync(request);
        return new GraphQLResult(JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone());
    }
}

internal sealed record GraphQLResult(JsonElement Root)
{
    public JsonElement Data(string field) => Root.GetProperty("data").GetProperty(field);

    public bool HasErrors => Root.TryGetProperty("errors", out var e) && e.GetArrayLength() > 0;

    public string? ErrorCode => Extension("code");

    public string? Extension(string name) =>
        Root.TryGetProperty("errors", out var errors) && errors.GetArrayLength() > 0
        && errors[0].TryGetProperty("extensions", out var ext) && ext.TryGetProperty(name, out var value)
            ? value.ToString()
            : null;

    public override string ToString() => Root.ToString();
}
