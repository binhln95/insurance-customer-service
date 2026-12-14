namespace CustomerService.Infrastructure.Persistence.Numbering;

/// <summary>The last customer number issued in a tenant. One row per tenant.</summary>
public sealed class CustomerNumberSequence
{
    public Guid TenantId { get; init; }

    public long LastValue { get; set; }
}
