using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace CustomerService.IntegrationTests.Api;

/// <summary>
/// The real API (GraphQL, MediatR, EF Core, JWT bearer validation) against a throwaway Postgres container.
/// The Identity service is replaced by <see cref="FakeIdentityService"/>, which serves discovery and JWKS.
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
        builder.UseSetting("Jwt:Authority", FakeIdentityService.Authority);
        builder.UseSetting("Auth:Disabled", "false"); // tests exercise the real JWT check

        // The JWT handler downloads discovery + JWKS through this backchannel.
        builder.ConfigureTestServices(services =>
            services.Configure<JwtBearerOptions>(
                JwtBearerDefaults.AuthenticationScheme,
                options => options.BackchannelHttpHandler = Identity));
    }
}
