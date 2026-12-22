namespace ViajantesTurismo.Admin.Application.Tests.Steps.Tours;

[Binding]
public sealed class TourUpdateDetailsSteps(TourContext tourContext)
{
    [Given(@"a tour exists with identifier ""(.*)"" and has (\d+) booking")]
    public void GivenATourExistsWithIdentifierAndHasBooking(string identifier, int bookingCount)
    {
        tourContext.HaveStoredTour(new TourOptions(Identifier: identifier));
        for (var i = 0; i < bookingCount; i++)
        {
            tourContext.AddBooking(BookingRequests.For());
        }
    }

    [Given(@"a tour exists with identifier ""(.*)"" and name ""(.*)""")]
    public void GivenATourExistsWithIdentifierAndName(string identifier, string name) => tourContext.HaveStoredTour(new TourOptions(Identifier: identifier, Name: name));

    [Given(@"another tour exists with identifier ""(.*)""")]
    public void GivenAnotherTourExistsWithIdentifier(string identifier) => tourContext.TourStore.AddExistingTour(EntityBuilders.BuildTour(new TourOptions(
        Identifier: identifier,
        Name: "Another Tour")));

    [When(@"I try to update the tour details to identifier ""(.*)"" and name ""(.*)""")]
    [When(@"I update the tour details to identifier ""(.*)"" and name ""(.*)""")]
    public async Task WhenITryToUpdateTheTourDetailsToIdentifierAndName(string identifier, string name) => tourContext.UpdateResult = await tourContext.UpdateDetails(identifier, name);

    [When(@"I update the tour details to identifier with (.*) characters and name ""(.*)""")]
    public async Task WhenIUpdateTheTourDetailsToIdentifierWithCharactersAndName(int length, string name) => tourContext.UpdateResult = await tourContext.UpdateDetails(new string('X', length), name);

    [When(@"I update the tour details to identifier ""(.*)"" and name with (.*) characters")]
    public async Task WhenIUpdateTheTourDetailsToIdentifierAndNameWithCharacters(string identifier, int length) => tourContext.UpdateResult = await tourContext.UpdateDetails(identifier, new string('X', length));

    [Then("the tour details update should succeed")]
    public void ThenTheTourDetailsUpdateShouldSucceed() => tourContext.UpdateResult.ShouldNotBeNull().ShouldBeSuccess();

    [Then("the tour details update should fail")]
    public void ThenTheTourDetailsUpdateShouldFail() => tourContext.UpdateResult.ShouldHaveFailed();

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
