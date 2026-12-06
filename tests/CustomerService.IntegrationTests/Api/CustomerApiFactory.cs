using Duende.AspNetCore.Authentication.OAuth2Introspection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace CustomerService.IntegrationTests.Api;

/// <summary>
/// The real API (GraphQL, MediatR, EF Core, token introspection) against a throwaway Postgres container.
/// The Identity service is replaced by <see cref="FakeIdentityService"/>, which answers the introspection calls.
/// </summary>
public sealed class CustomerApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine").Build();

    internal FakeIdentityService Identity { get; } = new();

    public Task InitializeAsync() => _postgres.StartAsync();

    public new Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    internal GraphQLClient GraphQL(string? accessToken = null) => new(CreateClient(), accessToken);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:CustomerDb", _postgres.GetConnectionString());
        builder.UseSetting("Database:ApplyMigrationsOnStartup", "true");
        builder.UseSetting("IdentityService:Authority", FakeIdentityService.Authority);
        builder.UseSetting("IdentityService:ClientId", FakeIdentityService.ClientId);
        builder.UseSetting("IdentityService:ClientSecret", FakeIdentityService.ClientSecret);

        // The introspection handler calls Identity through this named HttpClient.
        builder.ConfigureTestServices(services =>
            services.AddHttpClient(OAuth2IntrospectionDefaults.BackChannelHttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => Identity));
    }
}
