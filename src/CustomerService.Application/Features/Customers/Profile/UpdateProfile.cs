using CustomerService.Application.Common.Exceptions;
using CustomerService.Application.Common.Interfaces;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Application.Features.Customers.Specifications;
using CustomerService.Domain.Customers;
using FluentValidation;

namespace CustomerService.Application.Features.Customers.Profile;

/// <summary>Replaces an individual customer's profile. Changing the legal name or date of birth requires <see cref="Reason"/>.</summary>
public sealed record UpdateIndividualProfileCommand(
    Guid CustomerId,
    string FirstName,
    string? MiddleName,
    string LastName,
    DateOnly DateOfBirth,
    Gender Gender,
    string? Nationality,
    string? Reason)
    : IChangeCustomerCommand;

public sealed class UpdateIndividualProfileCommandValidator : AbstractValidator<UpdateIndividualProfileCommand>
{
    public UpdateIndividualProfileCommandValidator()
    {
        RuleFor(x => x.CustomerId).IdRule();
        RuleFor(x => x.FirstName).RequiredNamePart();
        RuleFor(x => x.MiddleName).MaximumLength(PersonName.PartMaxLength);
        RuleFor(x => x.LastName).RequiredNamePart();
        RuleFor(x => x.DateOfBirth).NotEmpty();
        RuleFor(x => x.Gender).IsInEnum();
        RuleFor(x => x.Nationality).CountryCodeRule().When(x => !string.IsNullOrWhiteSpace(x.Nationality));
        RuleFor(x => x.Reason).ReasonRule();
    }
}

public sealed class UpdateIndividualProfileCommandHandler(IRepository<Customer, CustomerId> customers, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ChangeCustomerHandlerBase<UpdateIndividualProfileCommand>(customers, unitOfWork, clock)
{
    protected override Task ApplyAsync(Customer customer, UpdateIndividualProfileCommand request, DateTime utcNow, CancellationToken cancellationToken)
    {
        var profile = IndividualProfile.Create(
            PersonName.Create(request.FirstName, request.MiddleName, request.LastName),
            request.DateOfBirth,
            request.Gender,
            request.Nationality,
            utcNow);

        customer.UpdateIndividualProfile(profile, request.Reason, utcNow);
        return Task.CompletedTask;
    }
}

/// <summary>Replaces a corporate customer's profile. Changing the legal name, registration or tax number requires <see cref="Reason"/>.</summary>
public sealed record UpdateCorporateProfileCommand(
    Guid CustomerId,
    string LegalName,
    string? TradingName,
    string RegistrationNumber,
    string RegistrationCountry,
    string? TaxIdentificationNumber,
    DateOnly? IncorporationDate,
    string? Reason)
    : IChangeCustomerCommand;

public sealed class UpdateCorporateProfileCommandValidator : AbstractValidator<UpdateCorporateProfileCommand>
{
    public UpdateCorporateProfileCommandValidator()
    {
        RuleFor(x => x.CustomerId).IdRule();
        RuleFor(x => x.LegalName).NotEmpty().MaximumLength(CorporateProfile.NameMaxLength);
        RuleFor(x => x.TradingName).MaximumLength(CorporateProfile.NameMaxLength);
        RuleFor(x => x.RegistrationNumber).NotEmpty().MaximumLength(CorporateProfile.RegistrationNumberMaxLength + 20);
        RuleFor(x => x.RegistrationCountry).NotEmpty().Length(2);
        RuleFor(x => x.TaxIdentificationNumber).MaximumLength(CorporateProfile.TaxIdentificationNumberMaxLength + 20);
        RuleFor(x => x.Reason).ReasonRule();
    }
}

public sealed class UpdateCorporateProfileCommandHandler(IRepository<Customer, CustomerId> customers, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ChangeCustomerHandlerBase<UpdateCorporateProfileCommand>(customers, unitOfWork, clock)
{
    protected override async Task ApplyAsync(Customer customer, UpdateCorporateProfileCommand request, DateTime utcNow, CancellationToken cancellationToken)
    {
        var profile = CorporateProfile.Create(
            request.LegalName,
            request.TradingName,
            request.RegistrationNumber,
            request.RegistrationCountry,
            request.TaxIdentificationNumber,
            request.IncorporationDate,
            utcNow);

        if (customer.Corporate is { } current
            && (current.RegistrationNumber != profile.RegistrationNumber || current.RegistrationCountry != profile.RegistrationCountry)
            && await Customers.AnyAsync(new CustomerWithRegistrationNumberSpec(profile.RegistrationNumber, profile.RegistrationCountry, customer.Id), cancellationToken))
        {
            throw new ConflictException(CustomerErrorCodes.RegistrationNumberTaken, "Another customer already has this registration number.");
        }

        customer.UpdateCorporateProfile(profile, request.Reason, utcNow);
    }
}
