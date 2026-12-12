using ViajantesTurismo.Admin.Application.Tours.UpdateTour;

using ViajantesTurismo.Admin.Domain.Shared;

namespace ViajantesTurismo.Admin.Application.Tests.Steps.Tours;

[Binding]
public sealed class TourUpdateDetailsSteps(TourContext tourContext)
{
    [Given(@"a tour exists with identifier ""(.*)"" and has (\d+) booking")]
    public void GivenATourExistsWithIdentifierAndHasBooking(string identifier, int bookingCount)
    {
        tourContext.Tour = EntityBuilders.BuildTour(new TourOptions(Identifier: identifier));
        tourContext.TourStore.AddExistingTour(tourContext.Tour);
        for (var i = 0; i < bookingCount; i++)
        {
            tourContext.Tour.AddBooking(Guid.CreateVersion7(), new TourBookingRequest(
                Guid.CreateVersion7(),
                BikeType.Regular,
                RoomType.DoubleOccupancy,
                DiscountType.None), new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        }
    }

    [Given(@"a tour exists with identifier ""(.*)"" and name ""(.*)""")]
    public void GivenATourExistsWithIdentifierAndName(string identifier, string name)
    {
        tourContext.Tour = EntityBuilders.BuildTour(new TourOptions(
            Identifier: identifier,
            Name: name));
        tourContext.TourStore.AddExistingTour(tourContext.Tour);
    }

    [Given(@"another tour exists with identifier ""(.*)""")]
    public void GivenAnotherTourExistsWithIdentifier(string identifier)
    {
        var anotherTour = EntityBuilders.BuildTour(new TourOptions(
            Identifier: identifier,
            Name: "Another Tour"));
        tourContext.TourStore.AddExistingTour(anotherTour);
    }

    [When(@"I try to update the tour details to identifier ""(.*)"" and name ""(.*)""")]
    public async Task WhenITryToUpdateTheTourDetailsToIdentifierAndName(string identifier, string name)
    {
        var command = new UpdateTourCommand(
            tourContext.Tour.Id,
            static _ => true,
            identifier,
            name,
            tourContext.Tour.Schedule.StartDate,
            tourContext.Tour.Schedule.EndDate,
            tourContext.Tour.Pricing.BasePrice,
            tourContext.Tour.Pricing.SingleRoomSupplementPrice,
            tourContext.Tour.Pricing.RegularBikePrice,
            tourContext.Tour.Pricing.EBikePrice,
            tourContext.Tour.Pricing.Currency.Code,
            [.. tourContext.Tour.IncludedServices],
            tourContext.Tour.Capacity.MinCustomers,
            tourContext.Tour.Capacity.MaxCustomers);

        tourContext.UpdateResult = await tourContext.UpdateTourCommandHandler.Handle(command, CancellationToken.None);
    }

    [When(@"I update the tour details to identifier ""(.*)"" and name ""(.*)""")]
    public async Task WhenIUpdateTheTourDetailsToIdentifierAndName(string identifier, string name)
    {
        await WhenITryToUpdateTheTourDetailsToIdentifierAndName(identifier, name);
    }

    [When(@"I update the tour details to identifier with (.*) characters and name ""(.*)""")]
    public async Task WhenIUpdateTheTourDetailsToIdentifierWithCharactersAndName(int length, string name)
    {
        var longIdentifier = new string('X', length);
        var command = new UpdateTourCommand(
            tourContext.Tour.Id,
            static _ => true,
            longIdentifier,
            name,
            tourContext.Tour.Schedule.StartDate,
            tourContext.Tour.Schedule.EndDate,
            tourContext.Tour.Pricing.BasePrice,
            tourContext.Tour.Pricing.SingleRoomSupplementPrice,
            tourContext.Tour.Pricing.RegularBikePrice,
            tourContext.Tour.Pricing.EBikePrice,
            tourContext.Tour.Pricing.Currency.Code,
            [.. tourContext.Tour.IncludedServices],
            tourContext.Tour.Capacity.MinCustomers,
            tourContext.Tour.Capacity.MaxCustomers);

        tourContext.UpdateResult = await tourContext.UpdateTourCommandHandler.Handle(command, CancellationToken.None);
    }

    [When(@"I update the tour details to identifier ""(.*)"" and name with (.*) characters")]
    public async Task WhenIUpdateTheTourDetailsToIdentifierAndNameWithCharacters(string identifier, int length)
    {
        var longName = new string('X', length);
        var command = new UpdateTourCommand(
            tourContext.Tour.Id,
            static _ => true,
            identifier,
            longName,
            tourContext.Tour.Schedule.StartDate,
            tourContext.Tour.Schedule.EndDate,
            tourContext.Tour.Pricing.BasePrice,
            tourContext.Tour.Pricing.SingleRoomSupplementPrice,
            tourContext.Tour.Pricing.RegularBikePrice,
            tourContext.Tour.Pricing.EBikePrice,
            tourContext.Tour.Pricing.Currency.Code,
            [.. tourContext.Tour.IncludedServices],
            tourContext.Tour.Capacity.MinCustomers,
            tourContext.Tour.Capacity.MaxCustomers);

        tourContext.UpdateResult = await tourContext.UpdateTourCommandHandler.Handle(command, CancellationToken.None);
    }

    [Then("the tour details update should succeed")]
    public void ThenTheTourDetailsUpdateShouldSucceed()
    {
        tourContext.UpdateResult.ShouldNotBeNull();
        tourContext.UpdateResult.Value.IsSuccess.ShouldBeTrue($"Expected success but got error: {tourContext.UpdateResult.Value.ErrorDetails}");
    }

    [Then("the tour details update should fail")]
    public void ThenTheTourDetailsUpdateShouldFail()
    {
        tourContext.UpdateResult.ShouldNotBeNull();
        tourContext.UpdateResult.Value.IsSuccess.ShouldBeFalse();
    }

    [Then(@"the tour should have identifier ""(.*)""")]
    public async Task ThenTheTourShouldHaveIdentifier(string expectedIdentifier)
    {
        var tour = await tourContext.TourStore.GetById(tourContext.Tour.Id, CancellationToken.None);
        tour.ShouldNotBeNull();
        tour.Identifier.ShouldBe(expectedIdentifier);
    }

    [Then(@"the tour should have name ""(.*)""")]
    public async Task ThenTheTourShouldHaveName(string expectedName)
    {
        var tour = await tourContext.TourStore.GetById(tourContext.Tour.Id, CancellationToken.None);
        tour.ShouldNotBeNull();
        tour.Name.ShouldBe(expectedName);
    }

    [Then(@"the error should contain ""(.*)""")]
    public void ThenTheErrorShouldContain(string expectedText)
    {
        tourContext.UpdateResult.ShouldNotBeNull();
        var errorMessage = tourContext.UpdateResult.Value.ErrorDetails?.Detail ?? string.Empty;
        errorMessage.ShouldContain(expectedText, StringComparison.OrdinalIgnoreCase);
    }
}
