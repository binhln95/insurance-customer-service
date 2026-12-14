using CustomerService.Application.Common.Interfaces;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Domain.Customers;
using FluentValidation;

namespace CustomerService.Application.Features.Customers.Contacts;

/// <summary>Adds an email or phone. The first contact of a type becomes primary.</summary>
public sealed record AddCustomerContactCommand(Guid CustomerId, ContactInput Contact, bool MakePrimary) : IChangeCustomerCommand;

public sealed class AddCustomerContactCommandValidator : AbstractValidator<AddCustomerContactCommand>
{
    public AddCustomerContactCommandValidator()
    {
        RuleFor(x => x.CustomerId).IdRule();
        RuleFor(x => x.Contact).ContactRule();
    }
}

public sealed class AddCustomerContactCommandHandler(IRepository<Customer, CustomerId> customers, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ChangeCustomerHandlerBase<AddCustomerContactCommand>(customers, unitOfWork, clock)
{
    protected override Task ApplyAsync(Customer customer, AddCustomerContactCommand request, DateTime utcNow, CancellationToken cancellationToken)
    {
        customer.AddContact(request.Contact.Type, request.Contact.Value, request.MakePrimary, utcNow);
        return Task.CompletedTask;
    }
}

/// <summary>Changes a contact's value. Its type cannot change: remove it and add a new one instead.</summary>
public sealed record UpdateCustomerContactCommand(Guid CustomerId, Guid ContactId, string Value) : IChangeCustomerCommand;

public sealed class UpdateCustomerContactCommandValidator : AbstractValidator<UpdateCustomerContactCommand>
{
    public UpdateCustomerContactCommandValidator()
    {
        RuleFor(x => x.CustomerId).IdRule();
        RuleFor(x => x.ContactId).IdRule();
        RuleFor(x => x.Value).NotEmpty().MaximumLength(Email.MaxLength);
    }
}

public sealed class UpdateCustomerContactCommandHandler(IRepository<Customer, CustomerId> customers, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ChangeCustomerHandlerBase<UpdateCustomerContactCommand>(customers, unitOfWork, clock)
{
    protected override Task ApplyAsync(Customer customer, UpdateCustomerContactCommand request, DateTime utcNow, CancellationToken cancellationToken)
    {
        customer.UpdateContact(new ContactId(request.ContactId), request.Value, utcNow);
        return Task.CompletedTask;
    }
}

/// <summary>Removes a contact. An active customer keeps at least one.</summary>
public sealed record RemoveCustomerContactCommand(Guid CustomerId, Guid ContactId) : IChangeCustomerCommand;

public sealed class RemoveCustomerContactCommandValidator : AbstractValidator<RemoveCustomerContactCommand>
{
    public RemoveCustomerContactCommandValidator()
    {
        RuleFor(x => x.CustomerId).IdRule();
        RuleFor(x => x.ContactId).IdRule();
    }
}

public sealed class RemoveCustomerContactCommandHandler(IRepository<Customer, CustomerId> customers, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ChangeCustomerHandlerBase<RemoveCustomerContactCommand>(customers, unitOfWork, clock)
{
    protected override Task ApplyAsync(Customer customer, RemoveCustomerContactCommand request, DateTime utcNow, CancellationToken cancellationToken)
    {
        customer.RemoveContact(new ContactId(request.ContactId), utcNow);
        return Task.CompletedTask;
    }
}

public sealed record SetPrimaryCustomerContactCommand(Guid CustomerId, Guid ContactId) : IChangeCustomerCommand;

public sealed class SetPrimaryCustomerContactCommandValidator : AbstractValidator<SetPrimaryCustomerContactCommand>
{
    public SetPrimaryCustomerContactCommandValidator()
    {
        RuleFor(x => x.CustomerId).IdRule();
        RuleFor(x => x.ContactId).IdRule();
    }
}

public sealed class SetPrimaryCustomerContactCommandHandler(IRepository<Customer, CustomerId> customers, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ChangeCustomerHandlerBase<SetPrimaryCustomerContactCommand>(customers, unitOfWork, clock)
{
    protected override Task ApplyAsync(Customer customer, SetPrimaryCustomerContactCommand request, DateTime utcNow, CancellationToken cancellationToken)
    {
        customer.SetPrimaryContact(new ContactId(request.ContactId), utcNow);
        return Task.CompletedTask;
    }
}
