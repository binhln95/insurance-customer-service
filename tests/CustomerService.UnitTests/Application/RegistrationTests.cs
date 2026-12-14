using CustomerService.Application.Common.Exceptions;
using CustomerService.Application.Common.Interfaces;
using CustomerService.Application.Common.Specifications;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Application.Features.Customers.Duplicates;
using CustomerService.Application.Features.Customers.Registration;
using CustomerService.Domain.Customers;
using CustomerService.UnitTests.Domain;
using FluentAssertions;
using NSubstitute;

namespace CustomerService.UnitTests.Application;

public class RegistrationTests
{
    private readonly IRepository<Customer, CustomerId> _customers = Substitute.For<IRepository<Customer, CustomerId>>();
    private readonly ICustomerNumberGenerator _numbers = Substitute.For<ICustomerNumberGenerator>();
    private readonly ITenantContext _tenant = Substitute.For<ITenantContext>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
    private readonly List<Customer> _existing = [];

    public RegistrationTests()
    {
        _tenant.TenantId.Returns(CustomerTestData.TenantId);
        _clock.UtcNow.Returns(CustomerTestData.Now);
        _numbers.NextAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(CustomerNumber.FromSequence(7));
        // Duplicate detection: the repository returns what the specification's criteria select from _existing.
        _customers.ListAsync(Arg.Any<ISpecification<Customer>>(), Arg.Any<CancellationToken>())
            .Returns(call => _existing.Where(call.Arg<ISpecification<Customer>>().Criteria!.Compile()).ToList());
    }

    private CustomerRegistrar Registrar => new(_customers, _numbers, new CustomerDuplicateDetector(_customers), _tenant, _unitOfWork, _clock);

    private RegisterIndividualCustomerCommandHandler IndividualHandler => new(Registrar, _clock);

    private RegisterCorporateCustomerCommandHandler CorporateHandler => new(Registrar, _clock);

    private static RegisterIndividualCustomerCommand Jane(bool activate = false, bool acknowledge = false, string email = "jane@example.com") =>
        new("Jane", null, "Doe", new DateOnly(1990, 5, 17), Gender.Female, "sg",
            Contacts: [new ContactInput(ContactType.Email, email), new ContactInput(ContactType.Phone, "+65 6123 4567")],
            Addresses: [new AddressInput(AddressType.Residential, "1 Raffles Place", null, "Singapore", null, "048616", "sg")],
            Identifications: [new IdentificationInput(IdentificationType.NationalId, "S1234567D", "SG", null)],
            Activate: activate,
            AcknowledgePotentialDuplicates: acknowledge);

    [Fact]
    public async Task Registers_an_individual_with_children_and_a_new_number()
    {
        var result = await IndividualHandler.Handle(Jane(activate: true), CancellationToken.None);

        result.TenantId.Should().Be(CustomerTestData.TenantId);
        result.CustomerNumber.Should().Be("CUS-00000007");
        result.Type.Should().Be(CustomerType.Individual);
        result.Status.Should().Be(CustomerStatus.Active);
        result.Individual!.Nationality.Should().Be("SG");
        result.PrimaryEmail.Should().Be("jane@example.com");
        result.PrimaryPhone.Should().Be("+6561234567");
        result.Addresses.Should().ContainSingle().Which.IsPrimary.Should().BeTrue();
        result.Identifications.Should().ContainSingle().Which.MaskedNumber.Should().Be("*****567D");
        _customers.Received(1).Add(Arg.Is<Customer>(c => c.Id.Value == result.Id));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Registers_a_corporate_customer_as_registered_by_default()
    {
        var command = new RegisterCorporateCustomerCommand("Acme Pte. Ltd.", null, "201912345k", "sg", null, null);

        var result = await CorporateHandler.Handle(command, CancellationToken.None);

        result.Status.Should().Be(CustomerStatus.Registered);
        result.Corporate!.RegistrationNumber.Should().Be("201912345K");
        result.Individual.Should().BeNull();
    }

    [Fact]
    public async Task A_definite_duplicate_stops_registration_even_when_acknowledged()
    {
        var holder = CustomerTestData.NewIndividual(CustomerTestData.Person("Someone", "Else"));
        holder.AddIdentification(IdentificationType.NationalId, "S1234567D", "SG", null, CustomerTestData.Now);
        _existing.Add(holder);

        var act = () => IndividualHandler.Handle(Jane(acknowledge: true), CancellationToken.None);

        var error = (await act.Should().ThrowAsync<DuplicateCustomerException>()).Which;
        error.IsDefinite.Should().BeTrue();
        error.Matches.Single().Reasons.Should().Contain(DuplicateReason.SameIdentification);
        await _numbers.DidNotReceive().NextAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        _customers.DidNotReceive().Add(Arg.Any<Customer>());
    }

    [Fact]
    public async Task Likely_duplicates_must_be_acknowledged_and_are_then_recorded()
    {
        var twin = CustomerTestData.NewIndividual(CustomerTestData.Person("JANE", "doe"));
        twin.AddContact(ContactType.Email, "jane@example.com", false, CustomerTestData.Now);
        _existing.Add(twin);

        var act = () => IndividualHandler.Handle(Jane(), CancellationToken.None);
        var error = (await act.Should().ThrowAsync<DuplicateCustomerException>()).Which;
        error.IsDefinite.Should().BeFalse();
        error.Matches.Single().Reasons.Should().BeEquivalentTo([DuplicateReason.SameNameAndDateOfBirth, DuplicateReason.SameEmail]);

        Customer? added = null;
        _customers.When(r => r.Add(Arg.Any<Customer>())).Do(call => added = call.Arg<Customer>());

        await IndividualHandler.Handle(Jane(acknowledge: true), CancellationToken.None);

        added!.DomainEvents.OfType<CustomerRegisteredDomainEvent>().Single().AcknowledgedDuplicateOf.Should().Equal(twin.Id);
    }

    [Fact]
    public async Task Same_registration_number_is_a_definite_corporate_duplicate()
    {
        _existing.Add(CustomerTestData.NewCorporate(CustomerTestData.Company("Different Name Ltd", "201912345K")));

        var act = () => CorporateHandler.Handle(new RegisterCorporateCustomerCommand("Acme", null, "2019-12345-K", "SG", null, null), CancellationToken.None);

        (await act.Should().ThrowAsync<DuplicateCustomerException>()).Which.Matches.Single().Reasons
            .Should().Equal(DuplicateReason.SameRegistrationNumber);
    }

    [Fact]
    public async Task Requires_a_tenant()
    {
        _tenant.TenantId.Returns((Guid?)null);

        var act = () => IndividualHandler.Handle(Jane(), CancellationToken.None);

        (await act.Should().ThrowAsync<ForbiddenException>()).Which.Code.Should().Be("TENANT_REQUIRED");
    }
}
