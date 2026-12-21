using ViajantesTurismo.Admin.Application.Tours.CreateTour;

namespace ViajantesTurismo.Admin.Application.Tests.Steps.Tours;

[Binding]
public sealed class TourManagementSteps(TourContext tourContext)
{
    [Given(@"^a tour exists with identifier ""([^""]+)""$")]
    public void GivenATourExistsWithIdentifier(string identifier) => tourContext.TourStore.AddExistingTour(EntityBuilders.BuildTour(new TourOptions(
        Identifier: identifier,
        Name: "Existing Tour",
        IncludedServices: ["Accommodation", "Meals"])));

    [When(@"I attempt to create another tour with identifier ""(.*)""")]
    public async Task WhenIAttemptToCreateAnotherTourWithIdentifier(string identifier)
    {
        var command = new CreateTourCommand(
            Guid.CreateVersion7(),
            identifier,
            "Another Tour",
            DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime.AddMonths(2)),
            DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime.AddMonths(2).AddDays(7)),
            2500.00m,
            600.00m,
            120.00m,
            220.00m,
            "USD",
            ["Accommodation", "Meals"],
            4,
            12);

        tourContext.CommandResult = await tourContext.CreateTourCommandHandler.Handle(command, CancellationToken.None);
    }

    [Then("I should be informed that the tour identifier must be unique")]
    public void ThenIShouldBeInformedThatTheTourIdentifierMustBeUnique() => tourContext.CommandResult.ShouldHaveFailed().Detail.ShouldContain("already exists", StringComparison.OrdinalIgnoreCase);

    [Given(@"I have tour dates from ""(.*)"" to ""(.*)""")]
    public void GivenIHaveTourDatesFromTo(string startDateString, string endDateString)
    {
        tourContext.HaveValidDetails();
        tourContext.StartDate = DateTime.Parse(startDateString, CultureInfo.InvariantCulture).ToUniversalTime();
        tourContext.EndDate = DateTime.Parse(endDateString, CultureInfo.InvariantCulture).ToUniversalTime();
    }

    [Given(@"I have UTC tour dates from ""(.*)"" to ""(.*)""")]
    public void GivenIHaveUtcTourDatesFromTo(string startDateString, string endDateString)
    {
        tourContext.HaveValidDetails();
        tourContext.StartDate =
            DateTime.Parse(startDateString, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal);
        tourContext.EndDate =
            DateTime.Parse(endDateString, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal);
    }

    [Given(@"an existing tour with services ""(.*)""")]
    public void GivenAnExistingTourWithServices(string servicesString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(servicesString);
        tourContext.Tour = EntityBuilders.BuildTour(new TourOptions(IncludedServices: servicesString.Split(", ")));
    }

    [Given(@"I have tour details with identifier ""(.*)"" and name ""(.*)""")]
    public void GivenIHaveTourDetailsWithIdentifierAndName(string identifier, string name)
    {
        tourContext.HaveValidDetails();
        tourContext.Identifier = identifier;
        tourContext.Name = name;
    }

    [Given("I have tour details with identifier longer than 64 characters")]
    public void GivenIHaveTourDetailsWithIdentifierLongerThan64Characters()
    {
        tourContext.HaveValidDetails();
        tourContext.Identifier = new string('A', 65);
        tourContext.Name = "Valid Tour Name";
    }

    [Given("I have tour details with name longer than 128 characters")]
    public void GivenIHaveTourDetailsWithNameLongerThan128Characters()
    {
        tourContext.HaveValidDetails();
        tourContext.Identifier = "VALID2024";
        tourContext.Name = new string('A', 129);
    }

    [Given("I have tour details with multiple invalid values")]
    public void GivenIHaveTourDetailsWithMultipleInvalidValues()
    {
        tourContext.HaveValidDetails();
        tourContext.BasePrice = 0m;
        tourContext.SingleRoomSupplementPrice = 0m;
        tourContext.RegularBikePrice = 0m;
        tourContext.EBikePrice = 0m;
    }

    [Given("I have tour details with (base price|single room supplement|regular bike price|e-bike price) (.*)")]
    public void GivenIHaveTourDetailsWithPriceType(string priceType, decimal amount)
    {
        tourContext.HaveValidDetails();

        switch (priceType)
        {
            case "base price":
                tourContext.BasePrice = amount;
                break;
            case "single room supplement":
                tourContext.SingleRoomSupplementPrice = amount;
                break;
            case "regular bike price":
                tourContext.RegularBikePrice = amount;
                break;
            case "e-bike price":
                tourContext.EBikePrice = amount;
                break;
            default:
                throw new ArgumentException($"Unknown price type: {priceType}");
        }
    }

    [Given(@"I have tour details with services ""(.*)""")]
    public void GivenIHaveTourDetailsWithServices(string servicesString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(servicesString);
        tourContext.HaveValidDetails();
        tourContext.IncludedServices.Clear();
        foreach (var service in servicesString.Split(", "))
        {
            tourContext.IncludedServices.Add(service);
        }
    }

    [Given("I have tour details with base price (.*), single room (.*), regular bike (.*), e-bike (.*)")]
    public void GivenIHaveTourDetailsWithAllPrices(decimal basePrice, decimal singleRoom, decimal regularBike,
        decimal eBike)
    {
        tourContext.HaveValidDetails();
        tourContext.BasePrice = basePrice;
        tourContext.SingleRoomSupplementPrice = singleRoom;
        tourContext.RegularBikePrice = regularBike;
        tourContext.EBikePrice = eBike;
    }

    [When("I create the tour")]
    public void WhenICreateTheTour()
    {
        tourContext.Tour = EntityBuilders.BuildTour(new TourOptions(
            Schedule: new TourScheduleOptions(
                StartDate: tourContext.StartDate,
                EndDate: tourContext.EndDate)));
    }

    [When("I try to create the tour")]
    [When("I attempt to create the tour")]
    public void WhenITryToCreateTheTour() => tourContext.RecordCreation(tourContext.CreateFromDetails());

    [When(@"I update the services to ""(.*)""")]
    public void WhenIUpdateTheServicesTo(string servicesString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(servicesString);
        var services = servicesString.Split(", ");
        tourContext.Tour.UpdateIncludedServices(services);
    }

    [Then("the tour should be created successfully")]
    public void ThenTheTourShouldBeCreatedSuccessfully()
    {
        tourContext.Tour.ShouldNotBeNull();
    }

    [Then("I should not be able to create the tour")]
    public void ThenIShouldNotBeAbleToCreateTheTour()
    {
        if (tourContext.CreationResult.HasValue)
        {
            tourContext.CreationResult.ShouldHaveFailed();
        }
        else
        {
            tourContext.CommandResult.ShouldHaveFailed();
        }
    }

    [Then(@"the tour creation should fail with argument exception ""(.*)""")]
    public void ThenTheTourCreationShouldFailWithArgumentException(string expectedMessage) => tourContext.CreationResult.ShouldHaveFailed().ShouldMention(expectedMessage);

    [Then(@"the tour identifier should be ""(.*)""")]
    public void ThenTheTourIdentifierShouldBe(string expectedIdentifier)
    {
        tourContext.Tour.Identifier.ShouldBe(expectedIdentifier);
    }

    [Then(@"the tour name should be ""(.*)""")]
    public void ThenTheTourNameShouldBe(string expectedName)
    {
        tourContext.Tour.Name.ShouldBe(expectedName);
    }

    [Then("the tour base price should be (.*)")]
    public void ThenTheTourBasePriceShouldBe(decimal expectedPrice)
    {
        tourContext.Tour.Pricing.BasePrice.ShouldBe(expectedPrice);
    }

    [Then(@"the tour should include services ""(.*)""")]
    public void ThenTheTourShouldIncludeServices(string servicesString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(servicesString);
        var expectedServices = servicesString.Split(", ");
        tourContext.Tour.IncludedServices.Count.ShouldBe(expectedServices.Length);

        foreach (var service in expectedServices)
        {
            tourContext.Tour.IncludedServices.ShouldContain(service);
        }
    }

    [Then(@"the tour creation should fail with validation error for ""(.*)""")]
    public void ThenTheTourCreationShouldFailWithValidationErrorFor(string fieldName) => tourContext.CreationResult.ShouldHaveFailed().ShouldHaveInvalidField(fieldName);

    [Then("the tour creation should fail with multiple validation errors")]
    public void ThenTheTourCreationShouldFailWithMultipleValidationErrors()
    {
        var errors = tourContext.CreationResult.ShouldHaveFailed().ValidationErrors.ShouldNotBeNull();
        var totalErrors = errors.Values.SelectMany(messages => messages).Count();
        (totalErrors > 1).ShouldBeTrue($"Expected multiple validation errors but found {totalErrors}");
    }

    [Then("the tour single room supplement should be (.*)")]
    public void ThenTheTourSingleRoomSupplementShouldBe(decimal expectedPrice)
    {
        tourContext.Tour.Pricing.SingleRoomSupplementPrice.ShouldBe(expectedPrice);
    }

    [Then("the tour regular bike price should be (.*)")]
    public void ThenTheTourRegularBikePriceShouldBe(decimal expectedPrice)
    {
        tourContext.Tour.Pricing.RegularBikePrice.ShouldBe(expectedPrice);
    }

    [Then("the tour e-bike price should be (.*)")]
    public void ThenTheTourEBikePriceShouldBe(decimal expectedPrice)
    {
        tourContext.Tour.Pricing.EBikePrice.ShouldBe(expectedPrice);
    }

    [Then("the tour duration should be greater than (.*) days")]
    public void ThenTheTourDurationShouldBeGreaterThanDays(int days)
    {
        tourContext.Tour.ShouldNotBeNull();
        var duration = tourContext.Tour.Schedule.DurationDays;
        var assertionTarget3 = duration > days;
        assertionTarget3.ShouldBeTrue($"Expected duration greater than {days} days but got {duration:F1}");
    }

    [Then("the tour duration should be (.*) days")]
    public void ThenTheTourDurationShouldBeDays(int expectedDays)
    {
        tourContext.Tour.ShouldNotBeNull();
        var duration = tourContext.Tour.Schedule.DurationDays;
        duration.ShouldBe(expectedDays);
    }

    [Then(@"the tour StartDate should be ""(.*)""")]
    public void ThenTheTourStartDateShouldBe(string expectedDateString)
    {
        tourContext.Tour.ShouldNotBeNull();
        var expectedDate =
            DateTime.Parse(expectedDateString, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
        tourContext.Tour.Schedule.StartDate.ShouldBe(DateOnly.FromDateTime(expectedDate));
    }

    [Then(@"the tour EndDate should be ""(.*)""")]
    public void ThenTheTourEndDateShouldBe(string expectedDateString)
    {
        tourContext.Tour.ShouldNotBeNull();
        var expectedDate =
            DateTime.Parse(expectedDateString, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
        tourContext.Tour.Schedule.EndDate.ShouldBe(DateOnly.FromDateTime(expectedDate));
    }

    [Then("I should be informed that the end date must be after the start date")]
    public void ThenIShouldBeInformedThatTheEndDateMustBeAfterTheStartDate()
    {
        ThenTheTourCreationShouldFailWithArgumentException("End date must be after start date.");
    }

    [Then("I should be informed that tours must last at least 5 days")]
    public void ThenIShouldBeInformedThatToursMustLastAtLeast5Days()
    {
        ThenTheTourCreationShouldFailWithValidationErrorFor("schedule");
    }

    [Then("I should be informed that the identifier is too long")]
    [Then("I should be prompted to provide a tour identifier")]
    public void ThenIShouldBeInformedThatTheIdentifierIsTooLong()
    {
        ThenTheTourCreationShouldFailWithValidationErrorFor("identifier");
    }

    [Then("I should be informed that the name is too long")]
    [Then("I should be prompted to provide a tour name")]
    public void ThenIShouldBeInformedThatTheNameIsTooLong()
    {
        ThenTheTourCreationShouldFailWithValidationErrorFor("name");
    }

    [Then("I should be informed that prices must be positive")]
    [Then("I should be informed that the price exceeds our maximum rate")]
    public void ThenIShouldBeInformedThatPricesMustBePositive()
    {
        ThenTheTourCreationShouldFailWithValidationErrorFor("price");
    }
}
