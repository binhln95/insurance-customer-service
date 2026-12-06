namespace CustomerService.Api.GraphQL;

/// <summary>
/// Root mutation type. Each feature adds its fields in a <c>partial</c> file under <c>GraphQL/Mutations</c>.
/// Resolvers stay thin: map input to a MediatR command and send it.
/// </summary>
public sealed partial class Mutation;
