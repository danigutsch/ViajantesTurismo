using Microsoft.AspNetCore.Mvc;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Preconditions;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Preconditions;

/// <summary>Covers the entity tag of a tour and a customer, and the <c>If-Match</c> that guards an edit of their details.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[Trait(TestTraitNames.HostName, TestTraitValues.TestServerHost)]
public sealed class RecordPreconditionEndpointTests
{
    [Theory]
    [InlineData(RecordPreconditionTestHost.Tours)]
    [InlineData(RecordPreconditionTestHost.Customers)]
    public async Task The_entity_tag_of_a_read_guards_the_edit(string record)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var host = new RecordPreconditionTestHost(new FakeUnitOfWork());

        // Act
        using var read = await host.Read(record, ct);
        using var edit = await host.Edit(record, read.Headers.ETag?.ToString(), ct);

        // Assert
        var entityTag = read.Headers.ETag.ShouldNotBeNull();
        entityTag.IsWeak.ShouldBeFalse();
        entityTag.Tag.ShouldBe("\"1\"");
        edit.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        host.IsEdited(record).ShouldBeTrue();
    }

    [Theory]
    [InlineData(RecordPreconditionTestHost.Tours, null, HttpStatusCode.PreconditionRequired, "precondition_required")]
    [InlineData(RecordPreconditionTestHost.Customers, null, HttpStatusCode.PreconditionRequired, "precondition_required")]
    [InlineData(RecordPreconditionTestHost.Tours, "1", HttpStatusCode.BadRequest, "invalid_if_match")]
    [InlineData(RecordPreconditionTestHost.Customers, "1", HttpStatusCode.BadRequest, "invalid_if_match")]
    [InlineData(RecordPreconditionTestHost.Tours, "\"2\"", HttpStatusCode.PreconditionFailed, "precondition_failed")]
    [InlineData(RecordPreconditionTestHost.Customers, "\"2\"", HttpStatusCode.PreconditionFailed, "precondition_failed")]
    [InlineData(RecordPreconditionTestHost.Tours, "W/\"1\"", HttpStatusCode.PreconditionFailed, "precondition_failed")]
    public async Task An_edit_that_does_not_name_the_stored_version_changes_nothing(
        string record, string? ifMatch, HttpStatusCode expectedStatus, string expectedCode)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var unitOfWork = new FakeUnitOfWork();
        await using var host = new RecordPreconditionTestHost(unitOfWork);

        // Act
        using var edit = await host.Edit(record, ifMatch, ct);
        var problem = await edit.Content.ReadFromJsonAsync<ProblemDetails>(ct);

        // Assert
        edit.StatusCode.ShouldBe(expectedStatus);
        problem.ShouldNotBeNull().Extensions["code"].ShouldNotBeNull().ToString().ShouldBe(expectedCode);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
        host.IsEdited(record).ShouldBeFalse();
    }

    [Theory]
    [InlineData(RecordPreconditionTestHost.Tours)]
    [InlineData(RecordPreconditionTestHost.Customers)]
    public async Task An_edit_that_loses_the_race_at_the_save_answers_like_a_stale_version(string record)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var host = new RecordPreconditionTestHost(new LostRaceUnitOfWork());

        // Act
        using var edit = await host.Edit(record, "\"1\"", ct);
        var problem = await edit.Content.ReadFromJsonAsync<ProblemDetails>(ct);

        // Assert
        edit.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        problem.ShouldNotBeNull().Extensions["code"].ShouldNotBeNull().ToString().ShouldBe("precondition_failed");
    }
}
