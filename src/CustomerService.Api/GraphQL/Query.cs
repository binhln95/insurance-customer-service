namespace CustomerService.Api.GraphQL;

/// <summary>
/// Root query type. Each feature adds its fields in a <c>partial</c> file under <c>GraphQL/Queries</c>.
/// Resolvers stay thin: map arguments to a MediatR request and send it. Business logic lives in CustomerService.Application.
/// </summary>
public sealed partial class Query;
