using CustomerService.Application.Common.Interfaces;
using CustomerService.Infrastructure.Persistence;
using CustomerService.Infrastructure.Persistence.Audit;
using CustomerService.Infrastructure.Persistence.Numbering;
using CustomerService.Infrastructure.Persistence.Repositories;
using CustomerService.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CustomerService.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "CustomerDb";

    /// <remarks>
    /// The host must also register an <see cref="ITenantContext"/> and an <see cref="ICurrentUser"/>
    /// (the API reads both from the access token).
    /// </remarks>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<IDateTimeProvider, DateTimeProvider>();

        // The connection string is read when the DbContext is first created (not at registration),
        // so tests and hosts can still override configuration after AddInfrastructure runs.
        services.AddDbContext<CustomerDbContext>((sp, options) =>
        {
            var connectionString = sp.GetRequiredService<IConfiguration>().GetConnectionString(ConnectionStringName)
                ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is not configured.");

            options.UseCustomerDatabase(connectionString);
        });

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<CustomerDbContext>());
        services.AddScoped<ICustomerNumberGenerator, CustomerNumberGenerator>();
        services.AddScoped<IAuditTrail, AuditTrail>();

        // One generic repository for every aggregate root.
        services.AddScoped(typeof(IRepository<,>), typeof(Repository<,>));
        services.AddScoped(typeof(IReadRepository<,>), typeof(Repository<,>));

        return services;
    }

    /// <summary>Npgsql + snake_case naming, shared by the app, design-time tooling and tests.</summary>
    public static DbContextOptionsBuilder UseCustomerDatabase(this DbContextOptionsBuilder options, string connectionString) =>
        options
            .UseNpgsql(connectionString, npgsql => npgsql
                .MigrationsHistoryTable("__ef_migrations_history", CustomerDbContext.Schema))
            .UseSnakeCaseNamingConvention();
}
