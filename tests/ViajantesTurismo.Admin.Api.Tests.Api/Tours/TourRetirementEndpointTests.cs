using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Outcomes;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Tours;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing.Behavior;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Tours;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.EndpointCategory)]
[Trait(SharedKernel.Testing.TestTraitNames.HostName, SharedKernel.Testing.TestTraitValues.TestServerHost)]
public sealed class TourRetirementEndpointTests
{
    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Reader", HttpStatusCode.Forbidden)]
    [InlineData("Operator", HttpStatusCode.Forbidden)]
    public async Task Retirement_and_status_require_the_tour_delete_permission(string? role, HttpStatusCode expected)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var factory = AdminApiTestHost.Create();
        using var client = factory.CreateClient();
        if (role is not null)
        {
            AdminApiTestHost.ConfigureAuthenticatedClient(client, role);
        }

        var path = $"/api/v1/tours/{Guid.CreateVersion7()}";

        // Act
        using var deletion = await client.DeleteAsync(new Uri($"{path}?retirementId={Guid.CreateVersion7()}", UriKind.Relative), ct);
        using var status = await client.GetAsync(new Uri(path + "/retirement", UriKind.Relative), ct);

        // Assert
        deletion.StatusCode.ShouldBe(expected);
        status.StatusCode.ShouldBe(expected);
    }

    [Fact]
    public async Task A_repeated_retirement_is_already_created_and_the_status_shows_the_first_one()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tour = EntityBuilders.BuildTour();
        var unitOfWork = new FakeUnitOfWork();
        var tours = new FakeTourStore();
        tours.Add(tour);
        await using var factory = AdminApiTestHost.Create(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<ITourCommandStore>(tours));
            services.Replace(ServiceDescriptor.Singleton<IUnitOfWork>(unitOfWork));
            services.Replace(ServiceDescriptor.Singleton<IQueryService>(new TourRetirementQueries(tour, null)));
        });
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var retirementUri = new Uri($"/api/v1/tours/{tour.Id}?retirementId={Guid.CreateVersion7()}", UriKind.Relative);
        var statusUri = new Uri($"/api/v1/tours/{tour.Id}/retirement", UriKind.Relative);

        // Act
        using var retired = await client.DeleteAsync(retirementUri, ct);
        using var repeated = await client.DeleteAsync(retirementUri, ct);
        var problem = await repeated.Content.ReadFromJsonAsync<ProblemDetails>(ct);
        using var status = await client.GetAsync(statusUri, ct);
        var state = await status.Content.ReadFromJsonAsync<GetTourRetirementDto>(ct);

        // Assert
        retired.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        retired.Headers.Location.ShouldBe(statusUri);
        repeated.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        problem.ShouldNotBeNull().ProblemCode().ShouldBe(ApiProblemCodes.AlreadyCreated);
        tour.IsRetired.ShouldBeTrue();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
        status.StatusCode.ShouldBe(HttpStatusCode.OK);
        status.Headers.CacheControl.ShouldNotBeNull();
        status.Headers.CacheControl.NoStore.ShouldBeTrue();
        state.ShouldNotBeNull();
        state.TourId.ShouldBe(tour.Id);
        state.RetiredAt.ShouldBe(tour.RetiredAt.GetValueOrDefault());
        state.CompletedAt.ShouldBeNull();
    }

    [Fact]
    public async Task Retirement_rejects_active_bookings_and_returns_not_found_for_unknown_tours()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tour = EntityBuilders.BuildTour();
        BookingTestHelpers.AddSingleCustomerBooking(tour).IsSuccess.ShouldBeTrue();
        var tours = new FakeTourStore();
        tours.Add(tour);
        var unitOfWork = new FakeUnitOfWork();
        await using var factory = AdminApiTestHost.Create(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<ITourCommandStore>(tours));
            services.Replace(ServiceDescriptor.Singleton<IUnitOfWork>(unitOfWork));
            services.Replace(ServiceDescriptor.Singleton<IQueryService>(new TourRetirementQueries(tour, null)));
        });
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");

        // Act
        using var conflict = await client.DeleteAsync(new Uri($"/api/v1/tours/{tour.Id}?retirementId={Guid.CreateVersion7()}", UriKind.Relative), ct);
        using var missing = await client.DeleteAsync(new Uri($"/api/v1/tours/{Guid.Empty}?retirementId={Guid.CreateVersion7()}", UriKind.Relative), ct);
        using var status = await client.GetAsync(new Uri($"/api/v1/tours/{tour.Id}/retirement", UriKind.Relative), ct);

        // Assert
        conflict.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        missing.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        status.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?retirementId=00000000-0000-0000-0000-000000000000")]
    public async Task A_retirement_without_its_identifier_is_a_bad_request_and_keeps_the_tour(string query)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tour = EntityBuilders.BuildTour();
        var tours = new FakeTourStore();
        tours.Add(tour);
        var unitOfWork = new FakeUnitOfWork();
        await using var factory = AdminApiTestHost.Create(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<ITourCommandStore>(tours));
            services.Replace(ServiceDescriptor.Singleton<IUnitOfWork>(unitOfWork));
        });
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");

        // Act
        using var response = await client.DeleteAsync(new Uri($"/api/v1/tours/{tour.Id}{query}", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        tour.IsRetired.ShouldBeFalse();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }
}
