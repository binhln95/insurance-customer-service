using CustomerService.Application.Common.Exceptions;
using CustomerService.Application.Common.Interfaces;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Application.Features.Customers.Specifications;
using CustomerService.Domain.Customers;
using FluentValidation;

namespace CustomerService.Application.Features.Customers.Identifications;

internal static class IdentificationUniqueness
{
    /// <summary>An identity document identifies one customer: fail if another customer of the tenant holds it.</summary>
    public static async Task EnsureNotHeldByAnotherCustomerAsync(
        this IReadRepository<Customer, CustomerId> customers,
        IdentificationType type,
        string number,
        string issuingCountry,
        CustomerId customerId,
        CancellationToken cancellationToken)
    {
        var normalizedNumber = CustomerIdentification.NormalizeNumber(number);
        var country = issuingCountry.Trim().ToUpperInvariant();

        if (await customers.AnyAsync(new CustomerWithIdentificationSpec(type, normalizedNumber, country, customerId), cancellationToken))
        {
            throw new ConflictException(CustomerErrorCodes.IdentificationTaken, "This identification already belongs to another customer.");
        }
    }
}

/// <summary>Records an identity document (its details only, not a scan).</summary>
public sealed record AddCustomerIdentificationCommand(Guid CustomerId, IdentificationInput Identification) : IChangeCustomerCommand;

public sealed class AddCustomerIdentificationCommandValidator : AbstractValidator<AddCustomerIdentificationCommand>
{
    public AddCustomerIdentificationCommandValidator()
    {
        RuleFor(x => x.CustomerId).IdRule();
        RuleFor(x => x.Identification).IdentificationRule();
    }
}

public sealed class AddCustomerIdentificationCommandHandler(IRepository<Customer, CustomerId> customers, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ChangeCustomerHandlerBase<AddCustomerIdentificationCommand>(customers, unitOfWork, clock)
{
    protected override async Task ApplyAsync(Customer customer, AddCustomerIdentificationCommand request, DateTime utcNow, CancellationToken cancellationToken)
    {
        var input = request.Identification;
        await Customers.EnsureNotHeldByAnotherCustomerAsync(input.Type, input.Number, input.IssuingCountry, customer.Id, cancellationToken);
        customer.AddIdentification(input.Type, input.Number, input.IssuingCountry, input.ExpiryDate, utcNow);
    }
}

/// <summary>Corrects an identification record. High-impact: <see cref="Reason"/> is required and kept in the audit trail.</summary>
public sealed record UpdateCustomerIdentificationCommand(
    Guid CustomerId,
    Guid IdentificationId,
    string Number,
    string IssuingCountry,
    DateOnly? ExpiryDate,
    string Reason)
    : IChangeCustomerCommand;

public sealed class UpdateCustomerIdentificationCommandValidator : AbstractValidator<UpdateCustomerIdentificationCommand>
{
    public UpdateCustomerIdentificationCommandValidator()
    {
        RuleFor(x => x.CustomerId).IdRule();
        RuleFor(x => x.IdentificationId).IdRule();
        RuleFor(x => x.Number).NotEmpty().MaximumLength(CustomerIdentification.NumberMaxLength + 20);
        RuleFor(x => x.IssuingCountry).NotEmpty().Length(2);
        RuleFor(x => x.Reason).RequiredReasonRule();
    }
}

public sealed class UpdateCustomerIdentificationCommandHandler(IRepository<Customer, CustomerId> customers, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ChangeCustomerHandlerBase<UpdateCustomerIdentificationCommand>(customers, unitOfWork, clock)
{
    protected override async Task ApplyAsync(Customer customer, UpdateCustomerIdentificationCommand request, DateTime utcNow, CancellationToken cancellationToken)
    {
        var id = new IdentificationId(request.IdentificationId);
        if (customer.Identifications.FirstOrDefault(i => i.Id == id) is { } existing)
        {
            await Customers.EnsureNotHeldByAnotherCustomerAsync(existing.Type, request.Number, request.IssuingCountry, customer.Id, cancellationToken);
        }

        customer.UpdateIdentification(id, request.Number, request.IssuingCountry, request.ExpiryDate, request.Reason, utcNow);
    }
}

/// <summary>Removes an identification record. <see cref="Reason"/> is required and kept in the audit trail.</summary>
public sealed record RemoveCustomerIdentificationCommand(Guid CustomerId, Guid IdentificationId, string Reason) : IChangeCustomerCommand;

public sealed class RemoveCustomerIdentificationCommandValidator : AbstractValidator<RemoveCustomerIdentificationCommand>
{
    public RemoveCustomerIdentificationCommandValidator()
    {
        RuleFor(x => x.CustomerId).IdRule();
        RuleFor(x => x.IdentificationId).IdRule();
        RuleFor(x => x.Reason).RequiredReasonRule();
    }
}

public sealed class RemoveCustomerIdentificationCommandHandler(IRepository<Customer, CustomerId> customers, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ChangeCustomerHandlerBase<RemoveCustomerIdentificationCommand>(customers, unitOfWork, clock)
{
    protected override Task ApplyAsync(Customer customer, RemoveCustomerIdentificationCommand request, DateTime utcNow, CancellationToken cancellationToken)
    {
        customer.RemoveIdentification(new IdentificationId(request.IdentificationId), request.Reason, utcNow);
        return Task.CompletedTask;
    }
}
