using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Testing.Integration.Helpers;
using ViajantesTurismo.AppHost.Tests.Admin.Api.Infrastructure;
using ViajantesTurismo.Management.Web.StoredRecords;

namespace ViajantesTurismo.AppHost.Tests.Admin.Api.ApiClients;

/// <summary>Checks the edit forms of Management Web against the entity tags of the real Admin API.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.SmokeCategory)]
[TestScope(TestScope.Integration)]
public sealed class RecordEditApiTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task A_new_booking_changes_the_entity_tag_of_the_tour_and_does_not_stop_the_edit_of_its_details()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tours = new ToursApiClient(fixture.Client);
        var record = new TourRecord(tours);
        var typed = DtoBuilders.BuildCreateTourDto(name: "Opened tour");
        await record.Create(typed, ct);
        var opened = await record.ReadStored(typed, ct);
        var sut = new RecordEdit<CreateTourDto>(opened.Value.ShouldNotBeNull(), opened.ETag);
        var customer = await fixture.Client.CreateTestCustomer("Booked", "Later", ct);
        await new BookingsApiClient(fixture.Client).CreateBooking(DtoBuilders.BuildCreateBookingDto(typed.Id, customer.Id), ct);
        var booked = await tours.GetTourById(typed.Id, ct);

        var edited = typed with
        {
            Name = "Edited tour"
        };

        // Act
        var outcome = await sut.Save(edited, record, ct);

        // Assert
        booked.ETag.ShouldNotBe(opened.ETag);
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        var stored = await tours.GetTourById(typed.Id, ct);
        stored.Value.ShouldNotBeNull().Name.ShouldBe("Edited tour");
    }

    [Fact]
    public async Task The_second_of_two_people_who_edit_the_same_customer_stores_nothing()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var customers = new CustomersApiClient(fixture.Client, NullLogger<CustomersApiClient>.Instance);
        var record = new CustomerRecord(customers);
        var typed = DtoBuilders.BuildCreateCustomerDto(firstName: "Ana");
        await record.Create(typed, ct);
        var opened = await record.ReadStored(typed, ct);
        var first = new RecordEdit<CreateCustomerDto>(opened.Value.ShouldNotBeNull(), opened.ETag);
        var second = new RecordEdit<CreateCustomerDto>(opened.Value.ShouldNotBeNull(), opened.ETag);

        var movedHome = typed with
        {
            Address = typed.Address with
            {
                City = "Santos"
            }
        };
        var newWeight = typed with
        {
            PhysicalInfo = typed.PhysicalInfo with
            {
                WeightKg = 60m
            }
        };

        // Act
        var accepted = await first.Save(movedHome, record, ct);
        var refused = await second.Save(newWeight, record, ct);
        var direct = await record.Update(typed, opened.ETag.ShouldNotBeNull(), ct);

        // Assert
        accepted.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        refused.Kind.ShouldBe(HttpOutcomeKind.Conflict);
        second.ChangedByOthers.ShouldBeTrue();
        direct.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        var stored = await customers.GetCustomerById(typed.Id, ct);
        stored.Value.ShouldNotBeNull().Address.City.ShouldBe("Santos");
        stored.Value.ShouldNotBeNull().PhysicalInfo.WeightKg.ShouldBe(typed.PhysicalInfo.WeightKg);
    }
}
