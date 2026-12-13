namespace ViajantesTurismo.Admin.Application.Tests.Steps.Validation;

[Binding]
[Scope(Feature = "Address Validation")]
public sealed class AddressValidationSteps(CustomerContext context)
{
    [When("I attempt to create an address without a street")]
    public void WhenIAttemptToCreateAnAddressWithoutAStreet()
    {
        context.AddressResult = new AddressDefinition("", null, "Downtown", "10001", "New York", "NY", "US").ToPostalAddress();
    }

    [When(@"I attempt to create an address with a street of (\d+) characters")]
    public void WhenIAttemptToCreateAnAddressWithAStreetOfCharacters(int length)
    {
        context.AddressResult =
            new AddressDefinition(new string('A', length), null, "Downtown", "10001", "New York", "NY", "US").ToPostalAddress();
    }

    [When(@"I create an address with a street of (\d+) characters")]
    public void WhenICreateAnAddressWithAStreetOfCharacters(int length)
    {
        context.AddressResult =
            new AddressDefinition(new string('A', length), null, "Downtown", "10001", "New York", "NY", "US").ToPostalAddress();
    }

    [When("I attempt to create an address without a neighborhood")]
    public void WhenIAttemptToCreateAnAddressWithoutANeighborhood()
    {
        context.AddressResult = new AddressDefinition("123 Main St", null, "", "10001", "New York", "NY", "US").ToPostalAddress();
    }

    [When(@"I attempt to create an address with a neighborhood of (\d+) characters")]
    public void WhenIAttemptToCreateAnAddressWithANeighborhoodOfCharacters(int length)
    {
        context.AddressResult =
            new AddressDefinition("123 Main St", null, new string('C', length), "10001", "New York", "NY", "US").ToPostalAddress();
    }

    [When(@"I create an address with a neighborhood of (\d+) characters")]
    public void WhenICreateAnAddressWithANeighborhoodOfCharacters(int length)
    {
        context.AddressResult =
            new AddressDefinition("123 Main St", null, new string('C', length), "10001", "New York", "NY", "US").ToPostalAddress();
    }

    [When("I attempt to create an address without a postal code")]
    public void WhenIAttemptToCreateAnAddressWithoutAPostalCode()
    {
        context.AddressResult = new AddressDefinition("123 Main St", null, "Downtown", "", "New York", "NY", "US").ToPostalAddress();
    }

    [When(@"I attempt to create an address with a postal code of (\d+) characters")]
    public void WhenIAttemptToCreateAnAddressWithAPostalCodeOfCharacters(int length)
    {
        context.AddressResult = new AddressDefinition("123 Main St", null, "Downtown", new string('D', length), "New York", "NY", "US").ToPostalAddress();
    }

    [When(@"I create an address with a postal code of (\d+) characters")]
    public void WhenICreateAnAddressWithAPostalCodeOfCharacters(int length)
    {
        context.AddressResult = new AddressDefinition("123 Main St", null, "Downtown", new string('D', length), "New York", "NY", "US").ToPostalAddress();
    }

    [When("I attempt to create an address without a city")]
    public void WhenIAttemptToCreateAnAddressWithoutACity()
    {
        context.AddressResult = new AddressDefinition("123 Main St", null, "Downtown", "10001", "", "NY", "US").ToPostalAddress();
    }

    [When(@"I attempt to create an address with a city of (\d+) characters")]
    public void WhenIAttemptToCreateAnAddressWithACityOfCharacters(int length)
    {
        context.AddressResult =
            new AddressDefinition("123 Main St", null, "Downtown", "10001", new string('E', length), "NY", "US").ToPostalAddress();
    }

    [When(@"I create an address with a city of (\d+) characters")]
    public void WhenICreateAnAddressWithACityOfCharacters(int length)
    {
        context.AddressResult =
            new AddressDefinition("123 Main St", null, "Downtown", "10001", new string('E', length), "NY", "US").ToPostalAddress();
    }

    [When("I attempt to create an address without a state")]
    public void WhenIAttemptToCreateAnAddressWithoutAState()
    {
        context.AddressResult = new AddressDefinition("123 Main St", null, "Downtown", "10001", "New York", "", "US").ToPostalAddress();
    }

    [When(@"I attempt to create an address with a state of (\d+) characters")]
    public void WhenIAttemptToCreateAnAddressWithAStateOfCharacters(int length)
    {
        context.AddressResult = new AddressDefinition("123 Main St", null, "Downtown", "10001", "New York", new string('F', length), "US").ToPostalAddress();
    }

    [When(@"I create an address with a state of (\d+) characters")]
    public void WhenICreateAnAddressWithAStateOfCharacters(int length)
    {
        context.AddressResult = new AddressDefinition("123 Main St", null, "Downtown", "10001", "New York", new string('F', length), "US").ToPostalAddress();
    }

    [When("I attempt to create an address without a country")]
    public void WhenIAttemptToCreateAnAddressWithoutACountry()
    {
        context.AddressResult = new AddressDefinition("123 Main St", null, "Downtown", "10001", "New York", "NY", "").ToPostalAddress();
    }

    [When(@"I attempt to create an address with country ""(.*)""")]
    public void WhenIAttemptToCreateAnAddressWithCountry(string country)
    {
        context.AddressResult = new AddressDefinition("123 Main St", null, "Downtown", "10001", "New York", "NY", country).ToPostalAddress();
    }

    [When(@"I create an address with country ""(.*)""")]
    public void WhenICreateAnAddressWithCountry(string country)
    {
        context.AddressResult = new AddressDefinition("123 Main St", null, "Downtown", "10001", "New York", "NY", country).ToPostalAddress();
    }

    [Then(@"the country should be ""(.*)""")]
    public void ThenTheCountryShouldBe(string expected)
    {
        context.AddressResult.Value.Country.Value.ShouldBe(expected);
    }

    [When(@"I create an address with complement ""(.*)""")]
    public void WhenICreateAnAddressWithComplement(string complement)
    {
        context.AddressResult = new AddressDefinition("123 Main St", complement, "Downtown", "10001", "New York", "NY", "US").ToPostalAddress();
    }

    [When("I create an address without a complement")]
    public void WhenICreateAnAddressWithoutAComplement()
    {
        context.AddressResult = new AddressDefinition("123 Main St", null, "Downtown", "10001", "New York", "NY", "US").ToPostalAddress();
    }

    [When(@"I attempt to create an address with a complement of (\d+) characters")]
    public void WhenIAttemptToCreateAnAddressWithAComplementOfCharacters(int length)
    {
        context.AddressResult = new AddressDefinition("123 Main St", new string('B', length), "Downtown", "10001", "New York", "NY", "US").ToPostalAddress();
    }

    [When(@"I create an address with a complement of (\d+) characters")]
    public void WhenICreateAnAddressWithAComplementOfCharacters(int length)
    {
        context.AddressResult = new AddressDefinition("123 Main St", new string('B', length), "Downtown", "10001", "New York", "NY", "US").ToPostalAddress();
    }

    [When(
        @"I create an address with street ""([^""]*)"", city ""([^""]*)"", state ""([^""]*)"", country ""([^""]*)"", postal code ""([^""]*)"", and neighborhood ""([^""]*)""")]
    public void WhenICreateAnAddressWithAllFields(string street, string city, string state, string country,
        string postalCode, string neighborhood)
    {
        context.AddressResult = new AddressDefinition(street, null, neighborhood, postalCode, city, state, country).ToPostalAddress();
    }

    [When("I create an address with fields containing extra whitespace")]
    public void WhenICreateAnAddressWithFieldsContainingExtraWhitespace()
    {
        context.AddressResult = new AddressDefinition(
            "  123    Main    St  ",
            "  Apt   5B  ",
            "  Downtown    Area  ",
            "  10001  ",
            "  New York  ",
            "  NY  ",
            "  us  ").ToPostalAddress();
    }

    [Then("the address should be successfully created")]
    public void ThenTheAddressShouldBeSuccessfullyCreated()
    {
        context.AddressResult.IsSuccess.ShouldBeTrue(context.AddressResult.ErrorDetails?.Detail ?? "Address creation failed");
        context.AddressResult.Value.ShouldNotBeNull();
    }

    [Then("I should be informed that street is required")]
    public void ThenIShouldBeInformedThatStreetIsRequired()
    {
        context.AddressResult.IsFailure.ShouldBeTrue("Expected failure but got success");
        var errors = context.AddressResult.ErrorDetails?.ValidationErrors;
        var allErrors = errors?.Values.SelectMany(e => e).ToList() ?? new List<string>();
        allErrors.ShouldContain("Street is required.");
    }

    [Then("I should be informed that street cannot exceed 128 characters")]
    public void ThenIShouldBeInformedThatStreetCannotExceed128Characters()
    {
        context.AddressResult.IsFailure.ShouldBeTrue("Expected failure but got success");
        var errors = context.AddressResult.ErrorDetails?.ValidationErrors;
        var allErrors = errors?.Values.SelectMany(e => e).ToList() ?? new List<string>();
        allErrors.ShouldContain("Street cannot exceed 128 characters.");
    }

    [Then("I should be informed that neighborhood is required")]
    public void ThenIShouldBeInformedThatNeighborhoodIsRequired()
    {
        context.AddressResult.IsFailure.ShouldBeTrue("Expected failure but got success");
        var errors = context.AddressResult.ErrorDetails?.ValidationErrors;
        var allErrors = errors?.Values.SelectMany(e => e).ToList() ?? new List<string>();
        allErrors.ShouldContain("Neighborhood is required.");
    }

    [Then("I should be informed that neighborhood cannot exceed 128 characters")]
    public void ThenIShouldBeInformedThatNeighborhoodCannotExceed128Characters()
    {
        context.AddressResult.IsFailure.ShouldBeTrue("Expected failure but got success");
        var errors = context.AddressResult.ErrorDetails?.ValidationErrors;
        var allErrors = errors?.Values.SelectMany(e => e).ToList() ?? new List<string>();
        allErrors.ShouldContain("Neighborhood cannot exceed 128 characters.");
    }

    [Then("I should be informed that postal code is required")]
    public void ThenIShouldBeInformedThatPostalCodeIsRequired()
    {
        context.AddressResult.IsFailure.ShouldBeTrue("Expected failure but got success");
        var errors = context.AddressResult.ErrorDetails?.ValidationErrors;
        var allErrors = errors?.Values.SelectMany(e => e).ToList() ?? new List<string>();
        allErrors.ShouldContain("Postal code is required.");
    }

    [Then("I should be informed that postal code cannot exceed 32 characters")]
    public void ThenIShouldBeInformedThatPostalCodeCannotExceed32Characters()
    {
        context.AddressResult.IsFailure.ShouldBeTrue("Expected failure but got success");
        var errors = context.AddressResult.ErrorDetails?.ValidationErrors;
        var allErrors = errors?.Values.SelectMany(e => e).ToList() ?? new List<string>();
        allErrors.ShouldContain("Postal code cannot exceed 32 characters.");
    }

    [Then("I should be informed that city is required")]
    public void ThenIShouldBeInformedThatCityIsRequired()
    {
        context.AddressResult.IsFailure.ShouldBeTrue("Expected failure but got success");
        var errors = context.AddressResult.ErrorDetails?.ValidationErrors;
        var allErrors = errors?.Values.SelectMany(e => e).ToList() ?? new List<string>();
        allErrors.ShouldContain("City is required.");
    }

    [Then("I should be informed that city cannot exceed 128 characters")]
    public void ThenIShouldBeInformedThatCityCannotExceed128Characters()
    {
        context.AddressResult.IsFailure.ShouldBeTrue("Expected failure but got success");
        var errors = context.AddressResult.ErrorDetails?.ValidationErrors;
        var allErrors = errors?.Values.SelectMany(e => e).ToList() ?? new List<string>();
        allErrors.ShouldContain("City cannot exceed 128 characters.");
    }

    [Then("I should be informed that state is required")]
    public void ThenIShouldBeInformedThatStateIsRequired()
    {
        context.AddressResult.IsFailure.ShouldBeTrue("Expected failure but got success");
        var errors = context.AddressResult.ErrorDetails?.ValidationErrors;
        var allErrors = errors?.Values.SelectMany(e => e).ToList() ?? new List<string>();
        allErrors.ShouldContain("State is required.");
    }

    [Then("I should be informed that state cannot exceed 128 characters")]
    public void ThenIShouldBeInformedThatStateCannotExceed128Characters()
    {
        context.AddressResult.IsFailure.ShouldBeTrue("Expected failure but got success");
        var errors = context.AddressResult.ErrorDetails?.ValidationErrors;
        var allErrors = errors?.Values.SelectMany(e => e).ToList() ?? new List<string>();
        allErrors.ShouldContain("State cannot exceed 128 characters.");
    }

    [Then("I should be informed that country must be a valid ISO 3166-1 alpha-2 code")]
    public void ThenIShouldBeInformedThatCountryMustBeAnIsoCode()
    {
        context.AddressResult.IsFailure.ShouldBeTrue("Expected failure but got success");
        var errors = context.AddressResult.ErrorDetails?.ValidationErrors;
        errors.ShouldNotBeNull().Keys.ShouldContain("Country");
        errors["Country"].ShouldContain("Country must be a valid ISO 3166-1 alpha-2 code.");
    }

    [Then("I should be informed that complement cannot exceed 128 characters")]
    public void ThenIShouldBeInformedThatComplementCannotExceed128Characters()
    {
        context.AddressResult.IsFailure.ShouldBeTrue("Expected failure but got success");
        var errors = context.AddressResult.ErrorDetails?.ValidationErrors;
        var allErrors = errors?.Values.SelectMany(e => e).ToList() ?? new List<string>();
        allErrors.ShouldContain("Complement cannot exceed 128 characters.");
    }

    [Then(@"the complement should be ""(.*)""")]
    public void ThenTheComplementShouldBe(string expectedComplement)
    {
        context.AddressResult.Value.Complement.ShouldBe(expectedComplement);
    }

    [Then("the complement should be empty")]
    public void ThenTheComplementShouldBeEmpty()
    {
        context.AddressResult.Value.Complement.ShouldBeNull();
    }

    [Then("all address fields should have normalized whitespace")]
    public void ThenAllAddressFieldsShouldHaveNormalizedWhitespace()
    {
        context.AddressResult.Value.Street.ShouldBe("123 Main St");
        context.AddressResult.Value.Complement.ShouldBe("Apt 5B");
        context.AddressResult.Value.Neighborhood.ShouldBe("Downtown Area");
        context.AddressResult.Value.PostalCode.ShouldBe("10001");
        context.AddressResult.Value.City.ShouldBe("New York");
        context.AddressResult.Value.State.ShouldBe("NY");
        context.AddressResult.Value.Country.Value.ShouldBe("US");
    }
}
