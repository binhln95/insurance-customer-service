namespace CustomerService.Infrastructure.Persistence.Outbox;

/// <summary>
/// A domain event saved in the same transaction as the aggregate change that raised it.
/// A background publisher (not implemented yet) sends unprocessed rows to the message broker.
/// </summary>
public sealed class OutboxMessage
{
    public Guid Id { get; init; }

    /// <summary>CLR type name of the event, used by consumers to deserialize <see cref="Payload"/>.</summary>
    public string Type { get; init; } = null!;

    public string Payload { get; init; } = null!;

    public DateTime OccurredAt { get; init; }

    public DateTime? ProcessedAt { get; set; }

    public int AttemptCount { get; set; }

    public string? LastError { get; set; }
}
