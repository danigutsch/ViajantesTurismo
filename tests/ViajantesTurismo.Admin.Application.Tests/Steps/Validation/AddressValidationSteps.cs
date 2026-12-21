namespace ViajantesTurismo.Admin.Application.Tests.Steps.Validation;

[Binding]
[Scope(Feature = "Address Validation")]
public sealed class AddressValidationSteps(CustomerContext context)
{
    [When("I attempt to create an address without a street")]
    public void WhenIAttemptToCreateAnAddressWithoutAStreet() => context.AddressResult = (CustomerContext.ValidAddress with { Street = "" }).ToPostalAddress();

    [When(@"I create an address with a street of (\d+) characters")]
    [When(@"I attempt to create an address with a street of (\d+) characters")]
    public void WhenICreateAnAddressWithAStreetOfCharacters(int length) => context.AddressResult = (CustomerContext.ValidAddress with { Street = new string('A', length) }).ToPostalAddress();

    [When("I attempt to create an address without a neighborhood")]
    public void WhenIAttemptToCreateAnAddressWithoutANeighborhood() => context.AddressResult = (CustomerContext.ValidAddress with { Neighborhood = "" }).ToPostalAddress();

    [When(@"I create an address with a neighborhood of (\d+) characters")]
    [When(@"I attempt to create an address with a neighborhood of (\d+) characters")]
    public void WhenICreateAnAddressWithANeighborhoodOfCharacters(int length) => context.AddressResult = (CustomerContext.ValidAddress with { Neighborhood = new string('C', length) }).ToPostalAddress();

    [When("I attempt to create an address without a postal code")]
    public void WhenIAttemptToCreateAnAddressWithoutAPostalCode() => context.AddressResult = (CustomerContext.ValidAddress with { PostalCode = "" }).ToPostalAddress();

    [When(@"I create an address with a postal code of (\d+) characters")]
    [When(@"I attempt to create an address with a postal code of (\d+) characters")]
    public void WhenICreateAnAddressWithAPostalCodeOfCharacters(int length) => context.AddressResult = (CustomerContext.ValidAddress with { PostalCode = new string('D', length) }).ToPostalAddress();

    [When("I attempt to create an address without a city")]
    public void WhenIAttemptToCreateAnAddressWithoutACity() => context.AddressResult = (CustomerContext.ValidAddress with { City = "" }).ToPostalAddress();

    [When(@"I create an address with a city of (\d+) characters")]
    [When(@"I attempt to create an address with a city of (\d+) characters")]
    public void WhenICreateAnAddressWithACityOfCharacters(int length) => context.AddressResult = (CustomerContext.ValidAddress with { City = new string('E', length) }).ToPostalAddress();

    [When("I attempt to create an address without a state")]
    public void WhenIAttemptToCreateAnAddressWithoutAState() => context.AddressResult = (CustomerContext.ValidAddress with { State = "" }).ToPostalAddress();

    [When(@"I create an address with a state of (\d+) characters")]
    [When(@"I attempt to create an address with a state of (\d+) characters")]
    public void WhenICreateAnAddressWithAStateOfCharacters(int length) => context.AddressResult = (CustomerContext.ValidAddress with { State = new string('F', length) }).ToPostalAddress();

    [When("I attempt to create an address without a country")]
    public void WhenIAttemptToCreateAnAddressWithoutACountry() => context.AddressResult = (CustomerContext.ValidAddress with { Country = "" }).ToPostalAddress();

    [When(@"I create an address with country ""(.*)""")]
    [When(@"I attempt to create an address with country ""(.*)""")]
    public void WhenICreateAnAddressWithCountry(string country) => context.AddressResult = (CustomerContext.ValidAddress with { Country = country }).ToPostalAddress();

    [Then(@"the country should be ""(.*)""")]
    public void ThenTheCountryShouldBe(string expected)
    {
        context.AddressResult.Value.Country.Value.ShouldBe(expected);
    }

    [When(@"I create an address with complement ""(.*)""")]
    public void WhenICreateAnAddressWithComplement(string complement) => context.AddressResult = (CustomerContext.ValidAddress with { Complement = complement }).ToPostalAddress();

    [When("I create an address without a complement")]
    public void WhenICreateAnAddressWithoutAComplement() => context.AddressResult = CustomerContext.ValidAddress.ToPostalAddress();

    [When(@"I create an address with a complement of (\d+) characters")]
    [When(@"I attempt to create an address with a complement of (\d+) characters")]
    public void WhenICreateAnAddressWithAComplementOfCharacters(int length) => context.AddressResult = (CustomerContext.ValidAddress with { Complement = new string('B', length) }).ToPostalAddress();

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
    public void ThenTheAddressShouldBeSuccessfullyCreated() => context.AddressResult.ShouldBeSuccess().ShouldNotBeNull();

    [Then("I should be informed that street is required")]
    public void ThenIShouldBeInformedThatStreetIsRequired() => context.AddressResult.ShouldHaveFailed().ShouldReport("Street is required.");

    [Then("I should be informed that street cannot exceed 128 characters")]
    public void ThenIShouldBeInformedThatStreetCannotExceed128Characters() => context.AddressResult.ShouldHaveFailed().ShouldReport("Street cannot exceed 128 characters.");

    [Then("I should be informed that neighborhood is required")]
    public void ThenIShouldBeInformedThatNeighborhoodIsRequired() => context.AddressResult.ShouldHaveFailed().ShouldReport("Neighborhood is required.");

    [Then("I should be informed that neighborhood cannot exceed 128 characters")]
    public void ThenIShouldBeInformedThatNeighborhoodCannotExceed128Characters() => context.AddressResult.ShouldHaveFailed().ShouldReport("Neighborhood cannot exceed 128 characters.");

    [Then("I should be informed that postal code is required")]
    public void ThenIShouldBeInformedThatPostalCodeIsRequired() => context.AddressResult.ShouldHaveFailed().ShouldReport("Postal code is required.");

    [Then("I should be informed that postal code cannot exceed 32 characters")]
    public void ThenIShouldBeInformedThatPostalCodeCannotExceed32Characters() => context.AddressResult.ShouldHaveFailed().ShouldReport("Postal code cannot exceed 32 characters.");

    [Then("I should be informed that city is required")]
    public void ThenIShouldBeInformedThatCityIsRequired() => context.AddressResult.ShouldHaveFailed().ShouldReport("City is required.");

    [Then("I should be informed that city cannot exceed 128 characters")]
    public void ThenIShouldBeInformedThatCityCannotExceed128Characters() => context.AddressResult.ShouldHaveFailed().ShouldReport("City cannot exceed 128 characters.");

    [Then("I should be informed that state is required")]
    public void ThenIShouldBeInformedThatStateIsRequired() => context.AddressResult.ShouldHaveFailed().ShouldReport("State is required.");

    [Then("I should be informed that state cannot exceed 128 characters")]
    public void ThenIShouldBeInformedThatStateCannotExceed128Characters() => context.AddressResult.ShouldHaveFailed().ShouldReport("State cannot exceed 128 characters.");

    [Then("I should be informed that country must be a valid ISO 3166-1 alpha-2 code")]
    public void ThenIShouldBeInformedThatCountryMustBeAnIsoCode() => context.AddressResult.ShouldHaveFailed().ShouldHaveInvalidField("Country")
        .ShouldContain("Country must be a valid ISO 3166-1 alpha-2 code.");

    [Then("I should be informed that complement cannot exceed 128 characters")]
    public void ThenIShouldBeInformedThatComplementCannotExceed128Characters() => context.AddressResult.ShouldHaveFailed().ShouldReport("Complement cannot exceed 128 characters.");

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
        var address = context.AddressResult.ShouldBeSuccess();
        address.Street.ShouldBe("123 Main St");
        address.Complement.ShouldBe("Apt 5B");
        address.Neighborhood.ShouldBe("Downtown Area");
        address.PostalCode.ShouldBe("10001");
        address.City.ShouldBe("New York");
        address.State.ShouldBe("NY");
        address.Country.Value.ShouldBe("US");
    }
}
