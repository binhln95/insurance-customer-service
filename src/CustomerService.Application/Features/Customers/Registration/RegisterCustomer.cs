using CustomerService.Application.Common.Interfaces;
using CustomerService.Application.Common.Messaging;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Application.Features.Customers.Duplicates;
using CustomerService.Domain.Customers;
using FluentValidation;

namespace CustomerService.Application.Features.Customers.Registration;

/// <summary>What both registration commands have in common.</summary>
public interface IRegisterCustomerCommand
{
    IReadOnlyList<ContactInput>? Contacts { get; }

    /// <summary>The first address becomes primary.</summary>
    IReadOnlyList<AddressInput>? Addresses { get; }

    IReadOnlyList<IdentificationInput>? Identifications { get; }

    /// <summary>Activate straight away. The customer must then have a contact and an address (corporate: a registered address).</summary>
    bool Activate { get; }

    /// <summary>Register even though duplicate detection found likely (not definite) matches, after reviewing them.</summary>
    bool AcknowledgePotentialDuplicates { get; }
}

/// <summary>Registers an individual customer (a natural person) in the caller's tenant, in status <c>Registered</c> unless <see cref="Activate"/> is set.</summary>
public sealed record RegisterIndividualCustomerCommand(
    string FirstName,
    string? MiddleName,
    string LastName,
    DateOnly DateOfBirth,
    Gender Gender,
    string? Nationality,
    IReadOnlyList<ContactInput>? Contacts = null,
    IReadOnlyList<AddressInput>? Addresses = null,
    IReadOnlyList<IdentificationInput>? Identifications = null,
    bool Activate = false,
    bool AcknowledgePotentialDuplicates = false)
    : ICommand<CustomerDto>, IRegisterCustomerCommand
{
    public IndividualProfile ToProfile(DateTime utcNow) =>
        IndividualProfile.Create(PersonName.Create(FirstName, MiddleName, LastName), DateOfBirth, Gender, Nationality, utcNow);
}

/// <summary>Registers a corporate customer (a legal entity) in the caller's tenant, in status <c>Registered</c> unless <see cref="Activate"/> is set.</summary>
public sealed record RegisterCorporateCustomerCommand(
    string LegalName,
    string? TradingName,
    string RegistrationNumber,
    string RegistrationCountry,
    string? TaxIdentificationNumber,
    DateOnly? IncorporationDate,
    IReadOnlyList<ContactInput>? Contacts = null,
    IReadOnlyList<AddressInput>? Addresses = null,
    IReadOnlyList<IdentificationInput>? Identifications = null,
    bool Activate = false,
    bool AcknowledgePotentialDuplicates = false)
    : ICommand<CustomerDto>, IRegisterCustomerCommand
{
    public CorporateProfile ToProfile(DateTime utcNow) =>
        CorporateProfile.Create(LegalName, TradingName, RegistrationNumber, RegistrationCountry, TaxIdentificationNumber, IncorporationDate, utcNow);
}

internal static class RegistrationValidationRules
{
    public static void AddChildRules<T>(this AbstractValidator<T> validator)
        where T : IRegisterCustomerCommand
    {
        validator.RuleFor(x => x.Contacts).AtMost(Customer.MaxContacts);
        validator.RuleForEach(x => x.Contacts).ContactRule();
        validator.RuleFor(x => x.Addresses).AtMost(Customer.MaxAddresses);
        validator.RuleForEach(x => x.Addresses).AddressRule();
        validator.RuleFor(x => x.Identifications).AtMost(Customer.MaxIdentifications);
        validator.RuleForEach(x => x.Identifications).IdentificationRule();
    }
}

public sealed class RegisterIndividualCustomerCommandValidator : AbstractValidator<RegisterIndividualCustomerCommand>
{
    public RegisterIndividualCustomerCommandValidator()
    {
        RuleFor(x => x.FirstName).RequiredNamePart();
        RuleFor(x => x.MiddleName).MaximumLength(PersonName.PartMaxLength);
        RuleFor(x => x.LastName).RequiredNamePart();
        RuleFor(x => x.DateOfBirth).NotEmpty();
        RuleFor(x => x.Gender).IsInEnum();
        RuleFor(x => x.Nationality).CountryCodeRule().When(x => !string.IsNullOrWhiteSpace(x.Nationality));
        this.AddChildRules();
    }
}

public sealed class RegisterCorporateCustomerCommandValidator : AbstractValidator<RegisterCorporateCustomerCommand>
{
    public RegisterCorporateCustomerCommandValidator()
    {
        RuleFor(x => x.LegalName).NotEmpty().MaximumLength(CorporateProfile.NameMaxLength);
        RuleFor(x => x.TradingName).MaximumLength(CorporateProfile.NameMaxLength);
        RuleFor(x => x.RegistrationNumber).NotEmpty().MaximumLength(CorporateProfile.RegistrationNumberMaxLength + 20);
        RuleFor(x => x.RegistrationCountry).NotEmpty().Length(2);
        RuleFor(x => x.TaxIdentificationNumber).MaximumLength(CorporateProfile.TaxIdentificationNumberMaxLength + 20);
        this.AddChildRules();
    }
}

public sealed class RegisterIndividualCustomerCommandHandler(CustomerRegistrar registrar, IDateTimeProvider clock)
    : ICommandHandler<RegisterIndividualCustomerCommand, CustomerDto>
{
    public Task<CustomerDto> Handle(RegisterIndividualCustomerCommand request, CancellationToken cancellationToken)
    {
        var profile = request.ToProfile(clock.UtcNow);
        return registrar.RegisterAsync(
            request,
            DuplicateCandidates.For(CustomerType.Individual, profile, null, request),
            (tenantId, number, now, acknowledged) => Customer.RegisterIndividual(tenantId, number, profile, now, acknowledged),
            cancellationToken);
    }
}

public sealed class RegisterCorporateCustomerCommandHandler(CustomerRegistrar registrar, IDateTimeProvider clock)
    : ICommandHandler<RegisterCorporateCustomerCommand, CustomerDto>
{
    public Task<CustomerDto> Handle(RegisterCorporateCustomerCommand request, CancellationToken cancellationToken)
    {
        var profile = request.ToProfile(clock.UtcNow);
        return registrar.RegisterAsync(
            request,
            DuplicateCandidates.For(CustomerType.Corporate, null, profile, request),
            (tenantId, number, now, acknowledged) => Customer.RegisterCorporate(tenantId, number, profile, now, acknowledged),
            cancellationToken);
    }
}

internal static class DuplicateCandidates
{
    /// <summary>The candidate for a registration request; contact and document values are normalized as the domain stores them.</summary>
    public static DuplicateCandidate For(CustomerType type, IndividualProfile? individual, CorporateProfile? corporate, IRegisterCustomerCommand request) =>
        new(
            type,
            individual,
            corporate,
            (request.Contacts ?? []).Select(c => (c.Type, CustomerContact.Normalize(c.Type, c.Value))).ToList(),
            (request.Identifications ?? [])
                .Select(i => (i.Type, CustomerIdentification.NormalizeNumber(i.Number), i.IssuingCountry.Trim().ToUpperInvariant()))
                .ToList());
}

/// <summary>
/// The registration workflow shared by both customer types: duplicate detection, a new customer number,
/// the customer with its contacts, addresses and identifications, optional activation, then one save
/// (customer, outbox events and audit records in one transaction).
/// </summary>
public sealed class CustomerRegistrar(
    IRepository<Customer, CustomerId> customers,
    ICustomerNumberGenerator numbers,
    CustomerDuplicateDetector duplicates,
    ITenantContext tenant,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
{
    public async Task<CustomerDto> RegisterAsync(
        IRegisterCustomerCommand request,
        DuplicateCandidate candidate,
        Func<Guid, CustomerNumber, DateTime, IReadOnlyList<CustomerId>, Customer> create,
        CancellationToken cancellationToken)
    {
        var tenantId = tenant.RequireTenantId();
        var utcNow = clock.UtcNow;

        var acknowledged = await duplicates.EnsureMayRegisterAsync(candidate, request.AcknowledgePotentialDuplicates, cancellationToken);

        var customer = create(tenantId, await numbers.NextAsync(tenantId, cancellationToken), utcNow, acknowledged);

        foreach (var contact in request.Contacts ?? [])
        {
            customer.AddContact(contact.Type, contact.Value, makePrimary: false, utcNow);
        }

        foreach (var address in request.Addresses ?? [])
        {
            customer.AddAddress(address.Type, address.ToPostalAddress(), makePrimary: false, utcNow);
        }

        foreach (var identification in request.Identifications ?? [])
        {
            customer.AddIdentification(identification.Type, identification.Number, identification.IssuingCountry, identification.ExpiryDate, utcNow);
        }

        if (request.Activate)
        {
            customer.Activate(utcNow);
        }

        customers.Add(customer);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return CustomerDto.From(customer);
    }
}
