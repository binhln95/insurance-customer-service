using CustomerService.Application.Common.Behaviors;
using CustomerService.Application.Features.Customers.Duplicates;
using CustomerService.Application.Features.Customers.Registration;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace CustomerService.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;

        services.AddMediatR(config =>
        {
            config.RegisterServicesFromAssembly(assembly);

            // Order matters: outermost first.
            config.AddOpenBehavior(typeof(LoggingBehavior<,>));
            config.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });

        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);

        services.AddScoped<CustomerDuplicateDetector>();
        services.AddScoped<CustomerRegistrar>();

        return services;
    }
}
