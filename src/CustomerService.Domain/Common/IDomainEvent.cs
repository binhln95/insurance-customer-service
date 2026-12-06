namespace CustomerService.Domain.Common;

public interface IDomainEvent
{
    Guid EventId { get; }

    DateTime OccurredOnUtc { get; }
}

/// <summary>Base record for domain events. Events are immutable facts named in the past tense.</summary>
public abstract record DomainEvent(DateTime OccurredOnUtc) : IDomainEvent
{
    public Guid EventId { get; init; } = Uuid7.NewGuid();
}
