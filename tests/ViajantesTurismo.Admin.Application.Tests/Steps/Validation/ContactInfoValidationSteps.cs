namespace ViajantesTurismo.Admin.Application.Tests.Steps.Validation;

[Binding]
[Scope(Feature = "Contact Info Validation")]
public sealed class ContactInfoValidationSteps(CustomerContext context)
{
    [When(
        @"I create contact info with email ""([^""]*)"", mobile ""([^""]*)"", instagram ""([^""]*)"", facebook ""([^""]*)""")]
    public void WhenICreateContactInfoWithEmailInstagram(string email, string mobile, string instagram, string facebook)
    {
        context.ContactInfoResult = ContactInfo.Create(email, mobile, instagram, facebook);
    }

    [When(@"I create contact info with email ""([^""]*)""")]
    public void WhenICreateContactInfoWithEmail(string email)
    {
        context.ContactInfoResult = ContactInfo.Create(email, "+1234567890", null, null);
    }

    [When("I create contact info with email \"([^\"]*)\" and mobile \"([^\"]*)\"")]
    public void WhenICreateContactInfoWithEmail(string email, string mobile)
    {
        context.ContactInfoResult = ContactInfo.Create(email, mobile, null, null);
    }

    [When("I create contact info with null email")]
    [When("I attempt to create contact info with null email")]
    public void WhenICreateContactInfoWithNullEmail()
    {
        context.ContactInfoResult = ContactInfo.Create(null!, "+1234567890", null, null);
    }

    [When(@"I create contact info with email of (\d+) characters")]
    [When(@"I attempt to create contact info with email of (\d+) characters")]
    public void WhenICreateContactInfoWithEmailOfDCharacters(int length)
    {
        var email = "customer@" + new string('d', length - 13) + ".com";
        context.ContactInfoResult = ContactInfo.Create(email, "+1234567890", null, null);
    }

    [When(@"I create contact info with mobile ""(.*)""")]
    [When(@"I attempt to create contact info with mobile ""(.*)""")]
    public void WhenICreateContactInfoWithMobile(string mobile)
    {
        context.ContactInfoResult = ContactInfo.Create("test@example.com", mobile, null, null);
    }

    [When("I create contact info with null mobile")]
    [When("I attempt to create contact info with null mobile")]
    public void WhenICreateContactInfoWithNullMobile()
    {
        context.ContactInfoResult = ContactInfo.Create("test@example.com", null!, null, null);
    }

    [When(@"I create contact info with mobile of (\d+) characters")]
    [When(@"I attempt to create contact info with mobile of (\d+) characters")]
    public void WhenICreateContactInfoWithMobileOfDCharacters(int length)
    {
        var mobile = new string('1', length);
        context.ContactInfoResult = ContactInfo.Create("test@example.com", mobile, null, null);
    }

    [When(@"I create contact info with instagram ""(.*)""")]
    public void WhenICreateContactInfoWithInstagram(string instagram)
    {
        context.ContactInfoResult = ContactInfo.Create("test@example.com", "+1234567890", instagram, null);
    }

    [When("I create contact info with instagram null")]
    public void WhenICreateContactInfoWithInstagramNull()
    {
        context.ContactInfoResult = ContactInfo.Create("test@example.com", "+1234567890", null, null);
    }

    [When(@"I create contact info with Instagram of (\d+) characters")]
    [When(@"I attempt to create contact info with Instagram of (\d+) characters")]
    public void WhenICreateContactInfoWithInstagramOfDCharacters(int length)
    {
        var instagram = new string('a', length);
        context.ContactInfoResult = ContactInfo.Create("test@example.com", "+1234567890", instagram, null);
    }

    [When(@"I create contact info with facebook ""(.*)""")]
    public void WhenICreateContactInfoWithFacebook(string facebook)
    {
        context.ContactInfoResult = ContactInfo.Create("test@example.com", "+1234567890", null, facebook);
    }

    [When("I create contact info with facebook null")]
    public void WhenICreateContactInfoWithFacebookNull()
    {
        context.ContactInfoResult = ContactInfo.Create("test@example.com", "+1234567890", null, null);
    }

    [When(@"I create contact info with Facebook of (\d+) characters")]
    [When(@"I attempt to create contact info with Facebook of (\d+) characters")]
    public void WhenICreateContactInfoWithFacebookOfDCharacters(int length)
    {
        var facebook = new string('a', length);
        context.ContactInfoResult = ContactInfo.Create("test@example.com", "+1234567890", null, facebook);
    }

    [Then("the contact info should be created successfully")]
    public void ThenTheContactInfoShouldBeCreatedSuccessfully() => context.ContactInfoResult.ShouldBeSuccess().ShouldNotBeNull();

    [Then("the contact info creation should fail")]
    [Then("I should not be able to create the contact info")]
    public void ThenTheContactInfoCreationShouldFail() => context.ContactInfoResult.ShouldHaveFailed();

    [Then(@"the email should be ""(.*)""")]
    public void ThenTheEmailShouldBe(string expectedEmail)
    {
        context.ContactInfoResult.Value.Email.Value.ShouldBe(expectedEmail);
    }

    [Then(@"the mobile should be ""(.*)""")]
    public void ThenTheMobileShouldBe(string expectedMobile)
    {
        context.ContactInfoResult.Value.Mobile.Value.ShouldBe(expectedMobile);
    }

    [Then(@"the instagram should be ""(.*)""")]
    public void ThenTheInstagramShouldBe(string expectedInstagram)
    {
        context.ContactInfoResult.Value.Instagram.ShouldBe(expectedInstagram);
    }

    [Then("the instagram should be null")]
    public void ThenTheInstagramShouldBeNull()
    {
        context.ContactInfoResult.Value.Instagram.ShouldBeNull();
    }

    [Then("the facebook should be null")]
    public void ThenTheFacebookShouldBeNull()
    {
        context.ContactInfoResult.Value.Facebook.ShouldBeNull();
    }

    [Then(@"the error should be ""(.*)""")]
    public void ThenTheErrorShouldBe(string expectedError) => context.ContactInfoResult.ShouldHaveFailed().ShouldReport(expectedError);

    [When(@"I attempt to create contact info with email ""([^""]*)""$")]
    public void WhenIAttemptToCreateContactInfoWithEmail(string email)
    {
        WhenICreateContactInfoWithEmail(email);
    }

    [When(@"I attempt to create contact info with email ""(.*)"" and mobile ""(.*)""")]
    public void WhenIAttemptToCreateContactInfoWithEmailAndMobile(string email, string mobile)
    {
        context.ContactInfoResult = ContactInfo.Create(email, mobile, null, null);
    }

    [Then("I should be informed that (.+) is required")]
    public void ThenIShouldBeInformedThatFieldIsRequired(string fieldName) => context.ContactInfoResult.ShouldHaveFailed().ShouldHaveInvalidNamedField(fieldName);

    [Then(@"I should be informed that (.+) cannot exceed (\d+) characters")]
    public void ThenIShouldBeInformedThatFieldCannotExceedCharacters(string fieldName, int maxLength) => context.ContactInfoResult.ShouldHaveFailed().ShouldHaveInvalidNamedField(fieldName).ShouldStateLimit(maxLength);

    [Then("I should be informed that mobile must be a valid phone number")]
    public void ThenIShouldBeInformedThatMobileMustBeAValidPhoneNumber() => context.ContactInfoResult.ShouldHaveFailed().ShouldHaveInvalidField("Mobile").ShouldContain(
        "Mobile must be a phone number of 7 to 15 digits, optionally led by +, separated only by spaces, hyphens, dots or parentheses.");

    [Then("I should be informed that email must be in a valid format")]
    public void ThenIShouldBeInformedThatEmailMustBeInAValidFormat() => context.ContactInfoResult.ShouldHaveFailed().ShouldHaveInvalidNamedField("Email");
}
