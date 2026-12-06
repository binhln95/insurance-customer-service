namespace CustomerService.Application.Common.Exceptions;

/// <summary>The request conflicts with existing data, e.g. an email address already used by another customer.</summary>
public sealed class ConflictException(string code, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    /// <summary>Stable, machine-readable reason, e.g. <c>customer.email_taken</c>.</summary>
    public string Code { get; } = code;
}
