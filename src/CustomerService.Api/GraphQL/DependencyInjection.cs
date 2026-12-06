using CustomerService.Api.GraphQL.Errors;
using CustomerService.Api.GraphQL.Types;

namespace CustomerService.Api.GraphQL;

public static class DependencyInjection
{
    public static IServiceCollection AddGraphQLApi(this IServiceCollection services, IHostEnvironment environment)
    {
        services
            .AddGraphQLServer()
            // Apollo Federation v2 subgraph: exposes `_service { sdl }` and `_entities` so the
            // gateway (insurance-graphql-gateway) can compose it into the supergraph.
            .AddApolloFederation()
            .AddQueryType<Query>()
            .AddMutationType<Mutation>()
            .AddType<CustomerObjectType>()
            .AddType<AddressObjectType>()
            .AddType<CustomerPageObjectType>()
            .AddAuthorization()
            .AddErrorFilter<ApplicationErrorFilter>()
            .ModifyRequestOptions(options =>
                options.IncludeExceptionDetails = environment.IsDevelopment());

        return services;
    }
}
