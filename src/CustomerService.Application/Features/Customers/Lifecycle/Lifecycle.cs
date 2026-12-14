using CustomerService.Application.Common.Interfaces;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Domain.Customers;
using FluentValidation;

namespace CustomerService.Application.Features.Customers.Lifecycle;

/// <summary>Registered → Active. The customer needs a contact and an address (corporate: a registered address).</summary>
public sealed record ActivateCustomerCommand(Guid CustomerId) : IChangeCustomerCommand;

public sealed class ActivateCustomerCommandValidator : AbstractValidator<ActivateCustomerCommand>
{
    public ActivateCustomerCommandValidator() => RuleFor(x => x.CustomerId).IdRule();
}

public sealed class ActivateCustomerCommandHandler(IRepository<Customer, CustomerId> customers, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ChangeCustomerHandlerBase<ActivateCustomerCommand>(customers, unitOfWork, clock)
{
    protected override Task ApplyAsync(Customer customer, ActivateCustomerCommand request, DateTime utcNow, CancellationToken cancellationToken)
    {
        customer.Activate(utcNow);
        return Task.CompletedTask;
    }
}

/// <summary>Registered or Active → Inactive. Not a deletion, and existing policies and claims are not changed.</summary>
public sealed record DeactivateCustomerCommand(Guid CustomerId, string Reason) : IChangeCustomerCommand;

public sealed class DeactivateCustomerCommandValidator : AbstractValidator<DeactivateCustomerCommand>
{
    public DeactivateCustomerCommandValidator()
    {
        RuleFor(x => x.CustomerId).IdRule();
        RuleFor(x => x.Reason).RequiredReasonRule();
    }
}

public sealed class DeactivateCustomerCommandHandler(IRepository<Customer, CustomerId> customers, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ChangeCustomerHandlerBase<DeactivateCustomerCommand>(customers, unitOfWork, clock)
{
    protected override Task ApplyAsync(Customer customer, DeactivateCustomerCommand request, DateTime utcNow, CancellationToken cancellationToken)
    {
        customer.Deactivate(request.Reason, utcNow);
        return Task.CompletedTask;
    }
}

/// <summary>Inactive → Active, with a reason. The customer must still meet the activation requirements.</summary>
public sealed record ReactivateCustomerCommand(Guid CustomerId, string Reason) : IChangeCustomerCommand;

public sealed class ReactivateCustomerCommandValidator : AbstractValidator<ReactivateCustomerCommand>
{
    public ReactivateCustomerCommandValidator()
    {
        RuleFor(x => x.CustomerId).IdRule();
        RuleFor(x => x.Reason).RequiredReasonRule();
    }
}

public sealed class ReactivateCustomerCommandHandler(IRepository<Customer, CustomerId> customers, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ChangeCustomerHandlerBase<ReactivateCustomerCommand>(customers, unitOfWork, clock)
{
    protected override Task ApplyAsync(Customer customer, ReactivateCustomerCommand request, DateTime utcNow, CancellationToken cancellationToken)
    {
        customer.Reactivate(request.Reason, utcNow);
        return Task.CompletedTask;
    }
}
