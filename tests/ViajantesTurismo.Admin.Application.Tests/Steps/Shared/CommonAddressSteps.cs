namespace ViajantesTurismo.Admin.Application.Tests.Steps.Shared;

[Binding]
public sealed class CommonAddressSteps(CustomerContext context)
{
    [When(@"I create address with street ""([^""]*)"", city ""([^""]*)"", state ""([^""]*)"", country ""([^""]*)"", postal code ""([^""]*)""")]
    public void WhenICreateAddressWithStreetCityStateCountryPostalCode(string street, string city, string state, string country, string postalCode)
    {
        context.AddressResult = new AddressDefinition(street, null, "Downtown", postalCode, city, state, country).ToPostalAddress();
    }

    [When(@"I create address with street ""([^""]*)"", city ""([^""]*)"", state ""([^""]*)"", country ""([^""]*)"", postal code ""([^""]*)"", neighborhood ""([^""]*)""")]
    public void WhenICreateAddressWithAllFields(string street, string city, string state, string country, string postalCode, string neighborhood)
    {
        context.AddressResult = new AddressDefinition(street, null, neighborhood, postalCode, city, state, country).ToPostalAddress();
    }
}
