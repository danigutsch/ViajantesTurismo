using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>Named expectations about what reading a document source version reported.</summary>
internal static class DocumentSourceVersionReadAssertions
{
    /// <summary>Asserts that the read reported the customer of the source as not found, as a state conflict.</summary>
    public static void ShouldReportMissingCustomer(this DocumentSourceVersionRead source, DocumentSourceKind customer)
    {
        var expectedError = CustomerErrors.CustomerNotFound().ErrorDetails;
        source.Result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(expectedError?.Detail);
        source.MissingSource.ShouldBe(customer);
        source.AuditReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
    }
}
