using CustomerService.Application.Common.Interfaces;
using CustomerService.Application.Common.Messaging;
using CustomerService.Domain.Customers;

namespace CustomerService.Application.Features.Customers.Common;

/// <summary>A command that changes one existing customer and returns it as it is after the change.</summary>
public interface IChangeCustomerCommand : ICommand<CustomerDto>
{
    Guid CustomerId { get; }
}

/// <summary>
/// Load the customer (tenant-scoped), apply the change, save (state, outbox and audit in one transaction), return it.
/// Derived handlers only say what the change is.
/// </summary>
public abstract class ChangeCustomerHandlerBase<TCommand>(
    IRepository<Customer, CustomerId> customers,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<TCommand, CustomerDto>
    where TCommand : IChangeCustomerCommand
{
    protected IRepository<Customer, CustomerId> Customers { get; } = customers;

    public async Task<CustomerDto> Handle(TCommand request, CancellationToken cancellationToken)
    {
        var customer = await Customers.GetRequiredAsync(request.CustomerId, cancellationToken);

        await ApplyAsync(customer, request, clock.UtcNow, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return CustomerDto.From(customer);
    }

    protected abstract Task ApplyAsync(Customer customer, TCommand request, DateTime utcNow, CancellationToken cancellationToken);
}
