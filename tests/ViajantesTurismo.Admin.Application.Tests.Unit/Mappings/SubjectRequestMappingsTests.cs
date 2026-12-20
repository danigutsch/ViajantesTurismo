using SharedKernel.DocumentWorkflow;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Behavior;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Mappings;

public sealed class SubjectRequestMappingsTests
{
    private static readonly DateTimeOffset GeneratedAt = new(2030, 1, 5, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Documents_created_at_the_same_instant_are_listed_by_revision()
    {
        // Arrange
        var customerId = Guid.CreateVersion7();
        var lineageId = Guid.CreateVersion7();
        var bookingId = Guid.CreateVersion7();
        var first = new SubjectDocumentRecord(Guid.CreateVersion7(), lineageId, bookingId, DocumentType.BookingConfirmationContract, DocumentLifecycleStatus.Superseded, 1, GeneratedAt, GeneratedAt);
        var second = new SubjectDocumentRecord(Guid.CreateVersion7(), lineageId, bookingId, DocumentType.BookingConfirmationContract, DocumentLifecycleStatus.DraftGenerated, 2, GeneratedAt, null);
        var inventory = new SubjectRecordInventory(customerId, [second, first], []);

        // Act
        var export = SubjectRequestMappings.ToExport(Guid.CreateVersion7(), inventory, null, GeneratedAt);

        // Assert
        export.Documents.Select(document => document.Revision).ShouldBe([1, 2]);
    }

    [Fact]
    public void A_booking_the_subject_leads_is_exported_with_the_principal_role()
    {
        // Arrange
        var booking = new SubjectBookingRecord(Guid.CreateVersion7(), BookingStatus.Pending, IsPrincipal: true, HasNotes: false, HasFinancialRecords: false);
        var inventory = new SubjectRecordInventory(Guid.CreateVersion7(), [], [booking]);

        // Act
        var export = SubjectRequestMappings.ToExport(Guid.CreateVersion7(), inventory, null, GeneratedAt);

        // Assert
        export.Bookings.ShouldHaveSingleItem().Role.ShouldBe("Principal");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_export_says_a_companion_was_withheld_only_when_the_profile_names_one(bool hasCompanion)
    {
        // Arrange
        var customer = EntityBuilders.BuildCustomer(new CustomerOptions(CompanionId: hasCompanion ? Guid.CreateVersion7() : null));
        var inventory = new SubjectRecordInventory(customer.Id, [], []);

        // Act
        var export = SubjectRequestMappings.ToExport(Guid.CreateVersion7(), inventory, customer, GeneratedAt);

        // Assert
        export.Customer.ShouldNotBeNull().CompanionWithheld.ShouldBe(hasCompanion);
    }
}
