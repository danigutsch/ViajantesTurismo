using System.Text.Json;
using System.Text.Json.Nodes;
using ViajantesTurismo.Admin.Api.Tests.Api.Privacy;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Outcomes;

/// <summary>Builds valid requests to the Admin creates whose body carries the identifier of the new record.</summary>
internal static class CreateRequestCase
{
    private const string Tours = "/api/v1/tours/";
    private const string Customers = "/api/v1/customers/";
    private const string Bookings = "/api/v1/bookings/";
    private const string Staff = "/api/v1/staff";
    private const string SubjectRequests = "/api/v1/privacy/subject-requests";
    private const string Holds = "/api/v1/documents/01980000-0000-7000-8000-000000000001/holds";
    private const string HoldRelease = "/api/v1/documents/01980000-0000-7000-8000-000000000001/holds/01980000-0000-7000-8000-000000000002/release";

    /// <summary>The routes of the creates.</summary>
    public static TheoryData<string> Routes => [Tours, Customers, Bookings, Staff, SubjectRequests, Holds, HoldRelease];

    /// <summary>Creates the request for a new record with the identifier.</summary>
    public static HttpRequestMessage Create(string route, Guid id) => Create(route, Body(route, id));

    /// <summary>Creates the same request without the identifier member.</summary>
    public static HttpRequestMessage CreateWithoutId(string route)
    {
        var body = Body(route, Guid.CreateVersion7());
        body.Remove("id").ShouldBeTrue();
        return Create(route, body);
    }

    private static HttpRequestMessage Create(string route, JsonObject body) => new(HttpMethod.Post, new Uri(route, UriKind.Relative))
    {
        Content = JsonContent.Create(body)
    };

    private static JsonObject Body(string route, Guid id)
    {
        object body = route switch
        {
            Tours => DtoBuilders.BuildCreateTourDto() with { Id = id },
            Customers => DtoBuilders.BuildCreateCustomerDto() with { Id = id },
            Bookings => DtoBuilders.BuildCreateBookingDto(Guid.CreateVersion7(), Guid.CreateVersion7()) with { Id = id },
            Staff => new CreateStaffMemberDto { Id = id, SubjectId = "staff-0002", DisplayName = "Bruno", Role = StaffRoleDto.Admin },
            SubjectRequests => SubjectRequestApiTestData.Open(id, Guid.CreateVersion7(), ContractConstants.SubjectRequestKindAccess),
            Holds => new CreateDocumentHoldDto
            {
                Id = id,
                Basis = ContractConstants.DocumentHoldBasisLegalClaim,
                PurposeCode = "purpose.claim-001",
                AuthorityReference = "authority:case-0001",
                ReviewDueAt = new DateTimeOffset(2999, 1, 1, 0, 0, 0, TimeSpan.Zero)
            },
            HoldRelease => new ReleaseDocumentHoldDto { Id = id, ReasonCode = "reason.case-closed" },
            _ => throw new ArgumentOutOfRangeException(nameof(route), route, "Unknown create route."),
        };
        return JsonSerializer.SerializeToNode(body, body.GetType(), JsonSerializerOptions.Web) as JsonObject
            ?? throw new InvalidOperationException("A create body is a JSON object.");
    }
}
