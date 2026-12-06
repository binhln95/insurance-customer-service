using CustomerService.Application.Common.Exceptions;
using CustomerService.Application.Common.Interfaces;
using CustomerService.Application.Common.Specifications;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Application.Features.Customers.RegisterCustomer;
using CustomerService.Domain.Customers;
using CustomerService.UnitTests.Domain;
using FluentAssertions;
using NSubstitute;

namespace CustomerService.UnitTests.Application;

public class RegisterCustomerCommandHandlerTests
{
    private readonly IRepository<Customer, CustomerId> _customers = Substitute.For<IRepository<Customer, CustomerId>>();
    private readonly ITenantContext _tenant = Substitute.For<ITenantContext>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();

    public RegisterCustomerCommandHandlerTests()
    {
        _tenant.TenantId.Returns(CustomerTestData.TenantId);
        _clock.UtcNow.Returns(CustomerTestData.Now);
    }

    private RegisterCustomerCommandHandler Handler => new(_customers, _tenant, _unitOfWork, _clock);

    private static RegisterCustomerCommand Command(AddressInput? address = null) =>
        new("Jane", null, "Doe", new DateOnly(1990, 5, 17), Gender.Female, "jane@example.com", "+65 6123 4567", address);

    [Fact]
    public async Task Registers_the_customer_in_the_callers_tenant_and_saves()
    {
        var address = new AddressInput(AddressType.Residential, "1 Raffles Place", null, "Singapore", null, "048616", "sg");

        var result = await Handler.Handle(Command(address), CancellationToken.None);

        result.TenantId.Should().Be(CustomerTestData.TenantId);
        result.PhoneNumber.Should().Be("+6561234567");
        result.Addresses.Should().ContainSingle().Which.IsPrimary.Should().BeTrue();
        _customers.Received(1).Add(Arg.Is<Customer>(c => c.Id.Value == result.Id));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Rejects_an_email_already_used_in_the_tenant()
    {
        _customers.AnyAsync(Arg.Any<ISpecification<Customer>>(), Arg.Any<CancellationToken>()).Returns(true);

        var act = () => Handler.Handle(Command(), CancellationToken.None);

        (await act.Should().ThrowAsync<ConflictException>()).Which.Code.Should().Be(CustomerErrorCodes.EmailTaken);
        _customers.DidNotReceive().Add(Arg.Any<Customer>());
    }

    [Fact]
    public async Task Requires_a_tenant()
    {
        _tenant.TenantId.Returns((Guid?)null);

        var act = () => Handler.Handle(Command(), CancellationToken.None);

        (await act.Should().ThrowAsync<ForbiddenException>()).Which.Code.Should().Be("TENANT_REQUIRED");
    }
}
