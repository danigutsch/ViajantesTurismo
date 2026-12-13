using SharedKernel.Blazor;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Bookings;
using ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Bookings;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[TestScope(TestScope.Component)]
public sealed class DetailsPageDocumentsTests : BunitContext
{
    private const string CardSelector = "section[aria-labelledby='booking-documents-title']";

    private readonly FakeBookingsApiClient _bookings = new();
    private readonly FakeDocumentsApiClient _documents = new();
    private readonly BunitAuthorizationContext _authorization;

    public DetailsPageDocumentsTests()
    {
        Services.AddSingleton<IUiFailureReporter>(new RecordingUiFailureReporter());
        Services.AddSingleton(TimeProvider.System);
        _authorization = AddAuthorization();
        _authorization.SetAuthorized("staff@example.test", AuthorizationState.Authorized);
        _authorization.SetRoles("Admin");
        Services.AddSingleton<IBookingsApiClient>(_bookings);
        Services.AddSingleton<IDocumentsApiClient>(_documents);
    }

    [Fact]
    public async Task The_booking_links_to_each_generated_document_revision()
    {
        // Arrange
        var booking = BuildBookingDto();
        _bookings.AddBooking(booking);
        var contract = new GetDocumentSummaryDto
        {
            Id = Guid.CreateVersion7(),
            Type = DocumentTypeDto.BookingConfirmationContract,
            Revision = 2,
            Status = DocumentStatusDto.InReview,
            UpdatedAt = new DateTime(2026, 7, 11, 0, 0, 0, DateTimeKind.Utc)
        };
        var briefing = contract with
        {
            Id = Guid.CreateVersion7(),
            Type = DocumentTypeDto.PartnerBriefing,
            Revision = 1
        };
        _documents.BookingDocuments[booking.Id] = [contract, briefing];

        // Act
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, booking.Id));
        await cut.WaitForAssertionAsync(() => cut.FindAll($"{CardSelector} a").Count.ShouldBe(2));

        // Assert
        var links = cut.FindAll($"{CardSelector} a");
        links.Select(link => link.GetAttribute("href")).ShouldBe([$"/documents/{contract.Id}", $"/documents/{briefing.Id}"]);
        links.Select(link => link.TextContent.Trim()).ShouldBe(["Contract, revision 2", "Partner briefing, revision 1"]);
        cut.Find(CardSelector).TextContent.ShouldContain("In Review", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_booking_without_documents_says_so()
    {
        // Arrange
        var booking = BuildBookingDto();
        _bookings.AddBooking(booking);

        // Act
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, booking.Id));

        // Assert
        await cut.WaitForAssertionAsync(() =>
            cut.Find(CardSelector).TextContent.ShouldContain("No documents have been generated for this booking.", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_failure_to_list_documents_keeps_the_booking_visible()
    {
        // Arrange
        var booking = BuildBookingDto();
        _bookings.AddBooking(booking);
        _documents.ListForBookingFailure = HttpOutcomeKind.TransportFailure;

        // Act
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, booking.Id));

        // Assert
        await cut.WaitForAssertionAsync(() =>
            cut.Find($"{CardSelector} [role='alert']").TextContent.ShouldContain("The documents of this booking could not be loaded.", StringComparison.Ordinal));
        cut.Markup.ShouldContain("General Information", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Staff_without_the_admin_role_neither_see_nor_request_documents()
    {
        // Arrange
        _authorization.SetRoles("Operator");
        var booking = BuildBookingDto();
        _bookings.AddBooking(booking);

        // Act
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, booking.Id));
        await cut.WaitForAssertionAsync(() => cut.Markup.ShouldContain("General Information", StringComparison.Ordinal));

        // Assert
        cut.FindAll(CardSelector).ShouldBeEmpty();
        _documents.ListedBookingIds.ShouldBeEmpty();
    }
}
