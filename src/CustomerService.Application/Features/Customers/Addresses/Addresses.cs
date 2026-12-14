using CustomerService.Application.Common.Interfaces;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Domain.Customers;
using FluentValidation;

namespace CustomerService.Application.Features.Customers.Addresses;

/// <summary>Adds an address. The customer's first address always becomes primary.</summary>
public sealed record AddCustomerAddressCommand(Guid CustomerId, AddressInput Address, bool MakePrimary) : IChangeCustomerCommand;

public sealed class AddCustomerAddressCommandValidator : AbstractValidator<AddCustomerAddressCommand>
{
    public AddCustomerAddressCommandValidator()
    {
        RuleFor(x => x.CustomerId).IdRule();
        RuleFor(x => x.Address).AddressRule();
    }
}

public sealed class AddCustomerAddressCommandHandler(IRepository<Customer, CustomerId> customers, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ChangeCustomerHandlerBase<AddCustomerAddressCommand>(customers, unitOfWork, clock)
{
    protected override Task ApplyAsync(Customer customer, AddCustomerAddressCommand request, DateTime utcNow, CancellationToken cancellationToken)
    {
        customer.AddAddress(request.Address.Type, request.Address.ToPostalAddress(), request.MakePrimary, utcNow);
        return Task.CompletedTask;
    }
}

public sealed record UpdateCustomerAddressCommand(Guid CustomerId, Guid AddressId, AddressInput Address) : IChangeCustomerCommand;

public sealed class UpdateCustomerAddressCommandValidator : AbstractValidator<UpdateCustomerAddressCommand>
{
    public UpdateCustomerAddressCommandValidator()
    {
        RuleFor(x => x.CustomerId).IdRule();
        RuleFor(x => x.AddressId).IdRule();
        RuleFor(x => x.Address).AddressRule();
    }
}

public sealed class UpdateCustomerAddressCommandHandler(IRepository<Customer, CustomerId> customers, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ChangeCustomerHandlerBase<UpdateCustomerAddressCommand>(customers, unitOfWork, clock)
{
    protected override Task ApplyAsync(Customer customer, UpdateCustomerAddressCommand request, DateTime utcNow, CancellationToken cancellationToken)
    {
        customer.UpdateAddress(new AddressId(request.AddressId), request.Address.Type, request.Address.ToPostalAddress(), utcNow);
        return Task.CompletedTask;
    }
}

/// <summary>Removes an address. If it was primary, the oldest remaining address becomes primary.</summary>
public sealed record RemoveCustomerAddressCommand(Guid CustomerId, Guid AddressId) : IChangeCustomerCommand;

public sealed class RemoveCustomerAddressCommandValidator : AbstractValidator<RemoveCustomerAddressCommand>
{
    public RemoveCustomerAddressCommandValidator()
    {
        RuleFor(x => x.CustomerId).IdRule();
        RuleFor(x => x.AddressId).IdRule();
    }
}

public sealed class RemoveCustomerAddressCommandHandler(IRepository<Customer, CustomerId> customers, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ChangeCustomerHandlerBase<RemoveCustomerAddressCommand>(customers, unitOfWork, clock)
{
    protected override Task ApplyAsync(Customer customer, RemoveCustomerAddressCommand request, DateTime utcNow, CancellationToken cancellationToken)
    {
        customer.RemoveAddress(new AddressId(request.AddressId), utcNow);
        return Task.CompletedTask;
    }
}

public sealed record SetPrimaryCustomerAddressCommand(Guid CustomerId, Guid AddressId) : IChangeCustomerCommand;

public sealed class SetPrimaryCustomerAddressCommandValidator : AbstractValidator<SetPrimaryCustomerAddressCommand>
{
    public SetPrimaryCustomerAddressCommandValidator()
    {
        RuleFor(x => x.CustomerId).IdRule();
        RuleFor(x => x.AddressId).IdRule();
    }
}

public sealed class SetPrimaryCustomerAddressCommandHandler(IRepository<Customer, CustomerId> customers, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ChangeCustomerHandlerBase<SetPrimaryCustomerAddressCommand>(customers, unitOfWork, clock)
{
    protected override Task ApplyAsync(Customer customer, SetPrimaryCustomerAddressCommand request, DateTime utcNow, CancellationToken cancellationToken)
    {
        customer.SetPrimaryAddress(new AddressId(request.AddressId), utcNow);
        return Task.CompletedTask;
    }
}
