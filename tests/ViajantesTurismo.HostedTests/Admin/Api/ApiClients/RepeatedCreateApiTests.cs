using Microsoft.Extensions.Logging.Abstractions;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Testing.Integration.Helpers;
using ViajantesTurismo.HostedTests.Admin.Api.Infrastructure;
using ViajantesTurismo.Management.Web.StoredRecords;

namespace ViajantesTurismo.HostedTests.Admin.Api.ApiClients;

/// <summary>
/// Covers the create forms of Management Web against the values that the API really stores. Typed text that the API cleans up
/// must not look like a change by someone else, because the form would then refuse to save.
/// </summary>
[Trait(TestTraitNames.CategoryName, TestTraits.SmokeCategory)]
[TestScope(TestScope.Integration)]
public sealed class RepeatedCreateApiTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task Changes_to_a_tour_that_is_already_saved_are_saved_to_it()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        using var client = ConflictCodeClient.Create(fixture.Client);
        var tours = new ToursApiClient(client);
        var record = new TourRecord(tours);
        var sut = new RepeatedCreate<CreateTourDto>();
        var typed = DtoBuilders.BuildCreateTourDto(name: "  Repeated   create  tour ") with
        {
            Price = 1500.005m,
            IncludedServices = ["Hotel ", "hotel", "City  tour"]
        };
        var changed = typed with
        {
            Name = "Changed tour"
        };
        await sut.Submit(typed, record, ct);

        // Act
        var unchanged = await sut.Submit(typed, record, ct);
        var repeated = await sut.Submit(changed, record, ct);
        var status = sut.Status;
        var saved = await sut.Submit(changed, record, ct);

        // Assert
        unchanged.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        repeated.AlreadyExisted().ShouldBeTrue();
        status.ShouldBe(RepeatedCreateStatus.ChangesNotSaved);
        saved.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        var stored = await tours.GetTourById(typed.Id, ct);
        stored.Value.ShouldNotBeNull().Name.ShouldBe("Changed tour");
    }

    [Fact]
    public async Task Changes_to_a_customer_that_is_already_saved_are_saved_to_it()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        using var client = ConflictCodeClient.Create(fixture.Client);
        var customers = new CustomersApiClient(client, NullLogger<CustomersApiClient>.Instance);
        var record = new CustomerRecord(customers);
        var sut = new RepeatedCreate<CreateCustomerDto>();
        var typed = DtoBuilders.BuildCreateCustomerDto(
            firstName: " Ana  Maria ",
            lastName: "Silva",
            email: $"Repeated.{Guid.CreateVersion7():N}@Example.com",
            mobile: "+55 (11) 99999-9999");
        var changed = typed with
        {
            MedicalInfo = new MedicalInfoDto { Allergies = "Nuts ", AdditionalInfo = string.Empty }
        };
        await sut.Submit(typed, record, ct);

        // Act
        var repeated = await sut.Submit(changed, record, ct);
        var status = sut.Status;
        var saved = await sut.Submit(changed, record, ct);
        var savedAgain = await sut.Submit(changed, record, ct);

        // Assert
        repeated.AlreadyExisted().ShouldBeTrue();
        status.ShouldBe(RepeatedCreateStatus.ChangesNotSaved);
        saved.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        savedAgain.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        var stored = await customers.GetCustomerById(typed.Id, ct);
        stored.Value.ShouldNotBeNull().MedicalInfo.Allergies.ShouldBe("Nuts");
    }

    [Fact]
    public async Task A_customer_that_someone_else_changed_is_not_overwritten()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        using var client = ConflictCodeClient.Create(fixture.Client);
        var customers = new CustomersApiClient(client, NullLogger<CustomersApiClient>.Instance);
        var record = new CustomerRecord(customers);
        var sut = new RepeatedCreate<CreateCustomerDto>();
        var typed = DtoBuilders.BuildCreateCustomerDto(firstName: "Ana");
        var changed = typed with
        {
            PhysicalInfo = typed.PhysicalInfo with
            {
                WeightKg = 60m
            }
        };
        var byOthers = typed with
        {
            Address = typed.Address with
            {
                City = "Santos"
            }
        };
        await sut.Submit(typed, record, ct);
        await sut.Submit(changed, record, ct);
        var read = await record.ReadStored(typed, ct);
        await record.Update(byOthers, read.ETag.ShouldNotBeNull(), ct);

        // Act
        var outcome = await sut.Submit(changed, record, ct);

        // Assert
        outcome.AlreadyExisted().ShouldBeTrue();
        sut.Status.ShouldBe(RepeatedCreateStatus.ChangedByOthers);
        var stored = await customers.GetCustomerById(typed.Id, ct);
        stored.Value.ShouldNotBeNull().PhysicalInfo.WeightKg.ShouldBe(typed.PhysicalInfo.WeightKg);
        stored.Value.ShouldNotBeNull().Address.City.ShouldBe("Santos");
    }

    [Fact]
    public async Task A_saved_booking_is_recognised_as_the_latest_version()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        using var client = ConflictCodeClient.Create(fixture.Client);
        var tour = await client.CreateTestTour($"repeated-{Guid.CreateVersion7():N}"[..30], "Repeated booking", ct);
        var customer = await client.CreateTestCustomer("Repeated", "Booking", ct);
        var record = new BookingRecord(new BookingsApiClient(client));
        var sut = new RepeatedCreate<CreateBookingDto>();
        var typed = DtoBuilders.BuildCreateBookingDto(
            tourId: tour.Id,
            principalCustomerId: customer.Id,
            notes: " Window seat\nNear the door ",
            discountType: DiscountTypeDto.Percentage,
            discountAmount: 10.005m,
            discountReason: " Loyalty customer ");
        var earlier = typed with
        {
            Notes = "Another note"
        };
        await record.Create(typed, ct);
        await sut.Submit(earlier, record, ct);

        // Act
        var outcome = await sut.Submit(typed, record, ct);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        sut.Status.ShouldBe(RepeatedCreateStatus.None);
    }
}
