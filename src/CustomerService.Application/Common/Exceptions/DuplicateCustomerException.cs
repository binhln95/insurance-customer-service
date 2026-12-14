using CustomerService.Application.Features.Customers.Duplicates;

namespace CustomerService.Application.Common.Exceptions;

/// <summary>
/// Registration found existing customers that may be the same party.
/// <see cref="IsDefinite"/>: an identification or registration number already belongs to another customer, so the
/// registration cannot go ahead. Otherwise the matches are only likely (same name and date of birth, same email...):
/// the caller reviews them and may resubmit with <c>acknowledgePotentialDuplicates</c>.
/// </summary>
public sealed class DuplicateCustomerException(IReadOnlyList<DuplicateMatch> matches, bool isDefinite)
    : Exception(isDefinite
        ? "An identification or registration number already belongs to another customer."
        : "Possible duplicate customers found. Review them, then resubmit with acknowledgePotentialDuplicates: true to register anyway.")
{
    public IReadOnlyList<DuplicateMatch> Matches { get; } = matches;

    public bool IsDefinite { get; } = isDefinite;
}
