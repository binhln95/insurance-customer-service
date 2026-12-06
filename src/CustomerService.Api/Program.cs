using CustomerService.Api.Auth;
using CustomerService.Api.GraphQL;
using CustomerService.Application;
using CustomerService.Application.Common.Interfaces;
using CustomerService.Infrastructure;
using CustomerService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddApplication()
    .AddInfrastructure()
    .AddGraphQLApi(builder.Environment);

builder.Services.AddHealthChecks()
    .AddDbContextCheck<CustomerDbContext>("database", tags: ["ready"]);

// ---------------------------------------------------------------------------------------------------------
// Authentication: JWT bearer tokens issued by insurance-identity-service (the authority).
//
//   1. Users sign in at Identity (its `login` mutation) and send the access token as `Authorization: Bearer <token>`.
//   2. On the first request, the JWT handler downloads {Authority}/.well-known/openid-configuration and the public
//      signing keys (JWKS) it points to. Keys are cached and re-fetched when a token has an unknown key id.
//   3. Every token is checked here, with no call to Identity: RS256 signature against those keys, issuer,
//      audience and expiry.
// ---------------------------------------------------------------------------------------------------------
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ITenantContext, HttpTenantContext>();

// Fails at startup if the "Jwt" section is incomplete.
builder.Services.AddOptions<JwtOptions>()
    .BindConfiguration(JwtOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        // Read when the handler is first used, so environment variables and test settings apply.
        var jwt = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>()!;

        // Internal URL used to download discovery + JWKS (cached, keys refreshed automatically).
        o.Authority = jwt.Authority;
        o.RequireHttpsMetadata = jwt.RequireHttpsMetadata; // false only for plain-HTTP calls inside the network / local dev
        o.Audience = jwt.Audience;
        o.MapInboundClaims = false; // keep "sub", "tenant_id", "permission" as issued
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer, // the "iss" written in the token (may differ from the internal Authority URL)
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = IdentityClaims.Subject,
            RoleClaimType = IdentityClaims.Role,
        };
        // Why a token was rejected. Only the exception message is logged: never the token or the full exception.
        o.Events = new JwtBearerEvents
        {
            OnAuthenticationFailed = ctx =>
            {
                ctx.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                    .CreateLogger("CustomerService.Api.Auth.Jwt")
                    .LogWarning("JWT rejected: {Reason}", ctx.Exception.Message);
                return Task.CompletedTask;
            },
        };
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
