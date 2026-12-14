using CustomerService.Application.Common.Interfaces;
using CustomerService.Application.Common.Models;
using CustomerService.Domain.Customers;
using Microsoft.EntityFrameworkCore;

namespace CustomerService.Infrastructure.Persistence.Audit;

internal sealed class AuditTrail(CustomerDbContext db) : IAuditTrail
{
    public async Task<PagedResult<AuditRecordDto>> GetForCustomerAsync(CustomerId customerId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        // The tenant query filter applies here too.
        var query = db.AuditRecords.AsNoTracking().Where(a => a.CustomerId == customerId.Value);

        var total = await query.CountAsync(cancellationToken);
        var records = await query
            .OrderByDescending(a => a.OccurredAt)
            .ThenByDescending(a => a.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new AuditRecordDto(a.Id, a.CustomerId, a.Action, a.ActorId, a.Reason, a.ChangedFields, a.Details, a.OccurredAt))
            .ToListAsync(cancellationToken);

        return new PagedResult<AuditRecordDto>(records, page, pageSize, total);
    }
}
