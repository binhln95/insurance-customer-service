using CustomerService.Application.Common.Interfaces;
using CustomerService.Application.Common.Messaging;
using CustomerService.Application.Features.Customers.Registration;
using CustomerService.Domain.Customers;
using FluentValidation;

namespace CustomerService.Application.Features.Customers.Duplicates;

/// <summary>
/// Dry run of duplicate detection: which existing customers a registration would match, without registering.
/// Takes exactly one of the two registration requests.
/// </summary>
public sealed record FindPotentialDuplicatesQuery(
    RegisterIndividualCustomerCommand? Individual,
    RegisterCorporateCustomerCommand? Corporate)
    : IQuery<IReadOnlyList<DuplicateMatch>>;

public sealed class FindPotentialDuplicatesQueryValidator : AbstractValidator<FindPotentialDuplicatesQuery>
{
    public FindPotentialDuplicatesQueryValidator()
    {
        RuleFor(x => x).Must(x => (x.Individual is null) != (x.Corporate is null))
            .WithName("input")
            .WithMessage("Give exactly one of individual and corporate.");
        RuleFor(x => x.Individual!).SetValidator(new RegisterIndividualCustomerCommandValidator()).When(x => x.Individual is not null);
        RuleFor(x => x.Corporate!).SetValidator(new RegisterCorporateCustomerCommandValidator()).When(x => x.Corporate is not null);
    }
}

public sealed class FindPotentialDuplicatesQueryHandler(CustomerDuplicateDetector detector, IDateTimeProvider clock)
    : IQueryHandler<FindPotentialDuplicatesQuery, IReadOnlyList<DuplicateMatch>>
{
    public Task<IReadOnlyList<DuplicateMatch>> Handle(FindPotentialDuplicatesQuery request, CancellationToken cancellationToken)
    {
        var candidate = request.Individual is { } individual
            ? DuplicateCandidates.For(CustomerType.Individual, individual.ToProfile(clock.UtcNow), null, individual)
            : DuplicateCandidates.For(CustomerType.Corporate, null, request.Corporate!.ToProfile(clock.UtcNow), request.Corporate);

        return detector.FindAsync(candidate, cancellationToken);
    }
}
