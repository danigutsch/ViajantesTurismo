using Microsoft.EntityFrameworkCore;
using ViajantesTurismo.Admin.Application.Documents;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

/// <summary>Creates the exceptions a document command raises when it loses a race with another request.</summary>
internal static class DocumentRaceExceptions
{
    /// <summary>Creates the exception of the named family.</summary>
    public static Exception Create(string family) => family switch
    {
        nameof(DbUpdateConcurrencyException) => new DbUpdateConcurrencyException(),
        nameof(DocumentRevisionConflictException) => new DocumentRevisionConflictException(),
        nameof(DocumentBookingEligibilityConflictException) => new DocumentBookingEligibilityConflictException(),
        _ => throw new ArgumentOutOfRangeException(nameof(family), family, "Unsupported document exception family.")
    };
}
