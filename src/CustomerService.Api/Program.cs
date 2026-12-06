using CustomerService.Api.Auth;
using CustomerService.Api.GraphQL;
using CustomerService.Application;
using CustomerService.Application.Common.Interfaces;
using CustomerService.Infrastructure;
using CustomerService.Infrastructure.Persistence;
using Duende.AspNetCore.Authentication.OAuth2Introspection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddApplication()
    .AddInfrastructure()
    .AddGraphQLApi(builder.Environment);

builder.Services.AddHealthChecks()
    .AddDbContextCheck<CustomerDbContext>("database", tags: ["ready"]);

// ---------------------------------------------------------------------------------------------------------
// Authentication: insurance-identity-service decides, on every request, whether the caller is signed in.
//
//   1. Users sign in at the Identity service (its `login` mutation) and send the access token here as
//      `Authorization: Bearer <token>`.
//   2. This service does not judge the token itself. It forwards it to Identity's introspection endpoint
//      (POST {Authority}/connect/introspect, RFC 7662), authenticating as a registered client.
//   3. Identity answers `active: true` with the user's current tenant, roles and permissions, or `active: false`
//      for a forged, expired or logged-out token, or for a disabled user or a changed password.
//      Only an active answer lets the request through.
//   4. If Identity cannot be reached, the request is rejected as not authenticated.
// ---------------------------------------------------------------------------------------------------------
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ITenantContext, HttpTenantContext>();

builder.Services.AddOptions<IdentityServiceOptions>()
    .BindConfiguration(IdentityServiceOptions.SectionName)
    .ValidateDataAnnotations()
    .Validate(identity => identity.HasAllowedScheme, "IdentityService:Authority must use https (set IdentityService:RequireHttps=false only in development).")
    .ValidateOnStart();

builder.Services
    .AddAuthentication(OAuth2IntrospectionDefaults.AuthenticationScheme)
    .AddOAuth2Introspection();

// Configured from IOptions<IdentityServiceOptions> when first used, so configuration overrides (tests, env vars) apply.
builder.Services
    .AddOptions<OAuth2IntrospectionOptions>(OAuth2IntrospectionDefaults.AuthenticationScheme)
    .Configure<IOptions<IdentityServiceOptions>>((introspection, identityOptions) =>
    {
        var identity = identityOptions.Value;

        introspection.IntrospectionEndpoint = identity.IntrospectionEndpoint; // where every bearer token is sent
        introspection.ClientId = identity.ClientId;
        introspection.ClientSecret = identity.ClientSecret;
        introspection.NameClaimType = IdentityClaims.Subject;
        introspection.RoleClaimType = IdentityClaims.Role;

        // Identity's answer for a token is reused for CacheSeconds; 0 asks Identity every time.
        introspection.CacheDuration = TimeSpan.FromSeconds(identity.CacheSeconds);
        if (identity.CacheSeconds == 0)
        {
            introspection.SetCacheEntryFlags = HybridCacheEntryFlags.DisableLocalCache | HybridCacheEntryFlags.DisableDistributedCache;
        }
    });

// One policy per permission; GraphQL operations require them with [Authorize(Policy = ...)].
builder.Services.AddAuthorization(options =>
{
    foreach (var permission in Permissions.All)
    {
        options.AddPolicy(permission, policy => policy
            .RequireAuthenticatedUser()
            .RequireClaim(IdentityClaims.TenantId)
            .RequireClaim(IdentityClaims.Permission, permission));
    }
});

var app = builder.Build();

// Off by default; turned on for local runs (launch.json, docker-compose). Production runs migrations as a deploy step.
if (app.Configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup"))
{
    await app.Services.MigrateCustomerDatabaseAsync();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapGraphQL(); // POST /graphql; GET /graphql opens the Nitro IDE in a browser

// Liveness: the process is up (no dependencies checked). Readiness: it can also reach the database.
app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });

app.Run();

// Exposed for WebApplicationFactory in integration tests.
public partial class Program;
