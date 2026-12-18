using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

/// <summary>Sends one create through the Admin API client that owns the record.</summary>
internal static class RepeatedCreateSender
{
    /// <summary>Creates a tour.</summary>
    public const string Tour = "tour";

    /// <summary>Creates a customer.</summary>
    public const string Customer = "customer";

    /// <summary>Creates a booking.</summary>
    public const string Booking = "booking";

    /// <summary>Registers a staff member.</summary>
    public const string StaffMember = "staff-member";

    /// <summary>Opens a subject request.</summary>
    public const string SubjectRequest = "subject-request";

    /// <summary>Sends the create of the record with the identifier.</summary>
    public static async Task<HttpOutcome> Send(string record, HttpClient httpClient, Guid id, CancellationToken ct) => record switch
    {
        Tour => await new ToursApiClient(httpClient).CreateTour(AdminApiClientTestsHelpers.CreateTour() with { Id = id }, ct),
        Customer => await CustomersApiClientTestsHelpers.CreateSut(httpClient).CreateCustomer(BuildCreateCustomerDto() with { Id = id }, ct),
        Booking => await new BookingsApiClient(httpClient).CreateBooking(AdminApiClientTestsHelpers.CreateBooking() with { Id = id }, ct),
        StaffMember => await new StaffDirectoryApiClient(httpClient).Register(CreateStaffMember(id), ct),
        SubjectRequest => await new SubjectRequestApiClient(httpClient).Open(CreateSubjectRequest(id), ct),
        _ => throw new ArgumentOutOfRangeException(nameof(record), record, "Unknown record.")
    };

    private static CreateStaffMemberDto CreateStaffMember(Guid id) =>
        new()
        {
            Id = id,
            SubjectId = "subject-1",
            DisplayName = "Ada",
            Role = StaffRoleDto.Admin
        };

    private static CreateSubjectRequestDto CreateSubjectRequest(Guid id) =>
        new()
        {
            Id = id,
            Kind = ContractConstants.SubjectRequestKindAccess,
            SubjectCustomerId = Guid.CreateVersion7(),
            CaseReference = "case-1",
            ReceivedAt = new DateTimeOffset(2026, 11, 27, 9, 0, 0, TimeSpan.Zero)
        };
}
