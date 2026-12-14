using System.Data;
using CustomerService.Application.Common.Interfaces;
using CustomerService.Domain.Customers;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CustomerService.Infrastructure.Persistence.Numbering;

/// <summary>
/// Issues customer numbers from a per-tenant counter row, incremented atomically by one upsert statement,
/// so concurrent registrations never get the same number. The statement commits on its own (outside the
/// registration's transaction), which keeps the row lock short; a registration that then fails leaves a gap.
/// </summary>
internal sealed class CustomerNumberGenerator(CustomerDbContext db) : ICustomerNumberGenerator
{
    private const string NextValueSql = $"""
        INSERT INTO {CustomerDbContext.Schema}.customer_number_sequences (tenant_id, last_value)
        VALUES (@tenant_id, 1)
        ON CONFLICT (tenant_id) DO UPDATE SET last_value = customer_number_sequences.last_value + 1
        RETURNING last_value
        """;

    public async Task<CustomerNumber> NextAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        var connection = db.Database.GetDbConnection();
        var opened = false;
        if (connection.State != ConnectionState.Open)
        {
            await db.Database.OpenConnectionAsync(cancellationToken);
            opened = true;
        }

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = NextValueSql;
            command.Parameters.Add(new NpgsqlParameter("tenant_id", tenantId));

            var next = (long)(await command.ExecuteScalarAsync(cancellationToken))!;
            return CustomerNumber.FromSequence(next);
        }
        finally
        {
            if (opened)
            {
                await db.Database.CloseConnectionAsync();
            }
        }
    }
}
