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
            .AddType<IndividualProfileObjectType>()
            .AddType<CorporateProfileObjectType>()
            .AddType<ContactObjectType>()
            .AddType<AddressObjectType>()
            .AddType<IdentificationObjectType>()
            .AddType<CustomerPageObjectType>()
            .AddType<AuditRecordObjectType>()
            .AddType<AuditRecordPageObjectType>()
            .AddType<DuplicateMatchObjectType>()
            .AddAuthorization()
            .AddErrorFilter<ApplicationErrorFilter>()
            .ModifyRequestOptions(options =>
                options.IncludeExceptionDetails = environment.IsDevelopment());

        return services;
    }
}
