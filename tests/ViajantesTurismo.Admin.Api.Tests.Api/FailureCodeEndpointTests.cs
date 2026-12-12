using Microsoft.AspNetCore.Mvc;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Outcomes;

namespace ViajantesTurismo.Admin.Api.Tests.Api;

/// <summary>Covers the code that a client reads from every refused Admin command, whatever the reason.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[Trait(TestTraitNames.HostName, TestTraitValues.TestServerHost)]
public sealed class FailureCodeEndpointTests
{
    private const string Bookings = "/api/v1/bookings/";

    public static TheoryData<ResultStatus, HttpStatusCode, string> Failures => new()
    {
        { ResultStatus.Invalid, HttpStatusCode.BadRequest, "invalid" },
        { ResultStatus.NotFound, HttpStatusCode.NotFound, "not_found" },
        { ResultStatus.Conflict, HttpStatusCode.Conflict, "conflict" }
    };

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task A_refused_command_carries_the_code_of_its_failure(ResultStatus status, HttpStatusCode expectedStatus, string expectedCode)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var failure = status switch
        {
            ResultStatus.Invalid => Result.Invalid("The command is refused.", "tourId", "The tour is closed."),
            ResultStatus.NotFound => Result.NotFound("The command is refused."),
            _ => Result.Conflict("The command is refused."),
        };
        await using var host = OutcomeTestHost.Create(new FailingSender(failure));
        using var client = host.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        using var request = CreateRequestCase.Create(Bookings, Guid.CreateVersion7());

        // Act
        using var response = await client.SendAsync(request, ct);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(ct);

        // Assert
        response.StatusCode.ShouldBe(expectedStatus);
        problem.ShouldNotBeNull().Detail.ShouldBe("The command is refused.");
        problem.ProblemCode().ShouldBe(expectedCode);
    }
}
