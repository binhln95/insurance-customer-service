using CustomerService.Application.Common.Interfaces;

namespace CustomerService.Infrastructure.Services;

internal sealed class DateTimeProvider : IDateTimeProvider
{
    public DateTime UtcNow => DateTime.UtcNow;
}
