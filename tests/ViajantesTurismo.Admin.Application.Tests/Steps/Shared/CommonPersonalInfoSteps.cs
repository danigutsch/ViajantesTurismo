namespace ViajantesTurismo.Admin.Application.Tests.Steps.Shared;

[Binding]
[Scope(Feature = "Personal Information Validation")]
[Scope(Feature = "First Name Validation")]
[Scope(Feature = "Last Name Validation")]
[Scope(Feature = "Gender Validation")]
[Scope(Feature = "Nationality Validation")]
[Scope(Feature = "Occupation Validation")]
[Scope(Feature = "Birth Date Validation")]
[Scope(Feature = "Customer Management")]
[Scope(Feature = "Customer Creation")]
[Scope(Feature = "Customer Sanitization")]
public sealed class CommonPersonalInfoSteps(CustomerContext context)
{
    [Given("I have valid personal information")]
    public void GivenIHaveValidPersonalInformation() => context.HaveValidPersonalInformation();

    [When("I create the personal info")]
    public void WhenICreateThePersonalInfo() => context.PersonalInfoResult = context.CreatePersonalInfo();

    [Then("the creation should succeed")]
    [Then("the personal info should be successfully created")]
    public void ThenTheCreationShouldSucceed() => context.PersonalInfoResult.ShouldBeSuccess();

    [When(@"I attempt to create personal info with first name ""(.*)""")]
    [When(@"I create personal info with first name ""(.*)""")]
    public void WhenIAttemptToCreatePersonalInfoWithFirstName(string firstName)
    {
        context.HaveValidPersonalInformation();
        context.FirstName = firstName;
        context.PersonalInfoResult = context.CreatePersonalInfo();
    }

    [When("I attempt to create personal info with null first name")]
    public void WhenIAttemptToCreatePersonalInfoWithNullFirstName()
    {
        context.HaveValidPersonalInformation();
        context.FirstName = null!;
        context.PersonalInfoResult = context.CreatePersonalInfo();
    }

    [When(@"I attempt to create personal info with first name of (\d+) characters")]
    [When(@"I create personal info with first name of (\d+) characters")]
    public void WhenIAttemptToCreatePersonalInfoWithFirstNameOfCharacters(int characterCount)
    {
        context.HaveValidPersonalInformation();
        context.FirstName = new string('A', characterCount);
        context.PersonalInfoResult = context.CreatePersonalInfo();
    }

    [Then("I should be informed that first name is required")]
    public void ThenIShouldBeInformedThatFirstNameIsRequired() => context.PersonalInfoResult.ShouldHaveFailed().ShouldHaveInvalidField("FirstName");

    [Then(@"I should be informed that first name cannot exceed (\d+) characters")]
    public void ThenIShouldBeInformedThatFirstNameCannotExceedCharacters(int maxLength) => context.PersonalInfoResult.ShouldHaveFailed().ShouldHaveInvalidField("FirstName").ShouldStateLimit(maxLength);

    [Then("the personal info should contain the provided data")]
    public void ThenThePersonalInfoShouldContainTheProvidedData()
    {
        context.PersonalInfoResult.IsSuccess.ShouldBeTrue();

        var info = context.PersonalInfoResult.Value;
        info.FirstName.ShouldBe(context.FirstName, StringComparer.Ordinal);
        info.LastName.ShouldBe(context.LastName, StringComparer.Ordinal);
        info.Gender.ShouldBe(context.Gender, StringComparer.Ordinal);
        info.Nationality.ShouldBe(context.Nationality, StringComparer.Ordinal);
        info.Occupation.ShouldBe(context.Occupation, StringComparer.Ordinal);
    }

    [Then("the creation should fail")]
    [Then("I should not be able to create the personal info")]
    public void ThenTheCreationShouldFail() => context.PersonalInfoResult.ShouldHaveFailed();

    [Then(@"the error should be ""(.*)""")]
    public void ThenTheErrorShouldBe(string expectedError) => context.PersonalInfoResult.ShouldHaveFailed().ShouldReport(expectedError);

    [Given(@"I have personal information with first name ""(.*)""")]
    public void GivenIHavePersonalInformationWithFirstName(string firstName)
    {
        context.HaveValidPersonalInformation();
        context.FirstName = firstName;
    }

    [Given("I have personal information with null first name")]
    public void GivenIHavePersonalInformationWithNullFirstName()
    {
        context.HaveValidPersonalInformation();
        context.FirstName = null!;
    }

    [Given(@"I have personal information with last name ""(.*)""")]
    public void GivenIHavePersonalInformationWithLastName(string lastName)
    {
        context.HaveValidPersonalInformation();
        context.LastName = lastName;
    }

    [Given("I have personal information with null last name")]
    public void GivenIHavePersonalInformationWithNullLastName()
    {
        context.HaveValidPersonalInformation();
        context.LastName = null!;
    }

    [When("I attempt to create personal info with null last name")]
    public void WhenIAttemptToCreatePersonalInfoWithNullLastName()
    {
        context.HaveValidPersonalInformation();
        context.LastName = null!;
        context.PersonalInfoResult = context.CreatePersonalInfo();
    }

    [When(@"I attempt to create personal info with last name ""(.*)""")]
    [When(@"I create personal info with last name ""(.*)""")]
    public void WhenIAttemptToCreatePersonalInfoWithLastName(string lastName)
    {
        context.HaveValidPersonalInformation();
        context.LastName = lastName;
        context.PersonalInfoResult = context.CreatePersonalInfo();
    }

    [When(@"I attempt to create personal info with last name of (\d+) characters")]
    [When(@"I create personal info with last name of (\d+) characters")]
    public void WhenIAttemptToCreatePersonalInfoWithLastNameOfCharacters(int characterCount)
    {
        context.HaveValidPersonalInformation();
        context.LastName = new string('B', characterCount);
        context.PersonalInfoResult = context.CreatePersonalInfo();
    }

    [Then("I should be informed that last name is required")]
    public void ThenIShouldBeInformedThatLastNameIsRequired() => context.PersonalInfoResult.ShouldHaveFailed().ShouldHaveInvalidField("LastName");

    [Then(@"I should be informed that last name cannot exceed (\d+) characters")]
    public void ThenIShouldBeInformedThatLastNameCannotExceedCharacters(int maxLength) => context.PersonalInfoResult.ShouldHaveFailed().ShouldHaveInvalidField("LastName").ShouldStateLimit(maxLength);

    [Given(@"I have personal information with gender ""(.*)""")]
    public void GivenIHavePersonalInformationWithGender(string gender)
    {
        context.HaveValidPersonalInformation();
        context.Gender = gender;
    }

    [Given("I have personal information with null gender")]
    public void GivenIHavePersonalInformationWithNullGender()
    {
        context.HaveValidPersonalInformation();
        context.Gender = null!;
    }

    [Given(@"I have personal information with nationality ""(.*)""")]
    public void GivenIHavePersonalInformationWithNationality(string nationality)
    {
        context.HaveValidPersonalInformation();
        context.Nationality = nationality;
    }

    [Given("I have personal information with null nationality")]
    public void GivenIHavePersonalInformationWithNullNationality()
    {
        context.HaveValidPersonalInformation();
        context.Nationality = null!;
    }

    [Given(@"I have personal information with occupation ""(.*)""")]
    public void GivenIHavePersonalInformationWithOccupation(string occupation)
    {
        context.HaveValidPersonalInformation();
        context.Occupation = occupation;
    }

    [Given("I have personal information with null occupation")]
    public void GivenIHavePersonalInformationWithNullOccupation()
    {
        context.HaveValidPersonalInformation();
        context.Occupation = null!;
    }

    [Given("I have personal information with birth date in the future")]
    [Given("I have personal information with birth date one day in the future")]
    public void GivenIHavePersonalInformationWithBirthDateInTheFuture()
    {
        context.HaveValidPersonalInformation();
        context.BirthDate = TimeProvider.System.GetUtcNow().UtcDateTime.Date.AddDays(1);
    }

    [Given("I have personal information with birth date today")]
    public void GivenIHavePersonalInformationWithBirthDateToday()
    {
        context.HaveValidPersonalInformation();
        context.BirthDate = TimeProvider.System.GetUtcNow().UtcDateTime.Date;
    }

    [Given("I have personal information with birth date one day in the past")]
    public void GivenIHavePersonalInformationWithBirthDateOneDayInThePast()
    {
        context.HaveValidPersonalInformation();
        context.BirthDate = TimeProvider.System.GetUtcNow().UtcDateTime.Date.AddDays(-1);
    }

    [Given(@"I have personal information with birth date (\d+) years ago")]
    public void GivenIHavePersonalInformationWithBirthDateYearsAgo(int years)
    {
        context.HaveValidPersonalInformation();
        context.BirthDate = TimeProvider.System.GetUtcNow().UtcDateTime.Date.AddYears(-years);
    }

    [When("I attempt to create personal info with birth date in the future")]
    [When("I attempt to create personal info with birth date one day in the future")]
    public void WhenIAttemptToCreatePersonalInfoWithBirthDateInTheFuture()
    {
        context.HaveValidPersonalInformation();
        context.BirthDate = TimeProvider.System.GetUtcNow().UtcDateTime.Date.AddDays(1);
        context.PersonalInfoResult = context.CreatePersonalInfo();
    }

    [When("I create personal info with birth date today")]
    public void WhenICreatePersonalInfoWithBirthDateToday()
    {
        context.HaveValidPersonalInformation();
        context.BirthDate = TimeProvider.System.GetUtcNow().UtcDateTime.Date;
        context.PersonalInfoResult = context.CreatePersonalInfo();
    }

    [When("I create personal info with birth date one day in the past")]
    public void WhenICreatePersonalInfoWithBirthDateOneDayInThePast()
    {
        context.HaveValidPersonalInformation();
        context.BirthDate = TimeProvider.System.GetUtcNow().UtcDateTime.Date.AddDays(-1);
        context.PersonalInfoResult = context.CreatePersonalInfo();
    }

    [When(@"I create personal info with birth date (\d+) years ago")]
    public void WhenICreatePersonalInfoWithBirthDateYearsAgo(int years)
    {
        context.HaveValidPersonalInformation();
        context.BirthDate = TimeProvider.System.GetUtcNow().UtcDateTime.Date.AddYears(-years);
        context.PersonalInfoResult = context.CreatePersonalInfo();
    }

    [Then("I should be informed that birth date cannot be in the future")]
    public void ThenIShouldBeInformedThatBirthDateCannotBeInTheFuture() => context.PersonalInfoResult.ShouldHaveFailed().ShouldHaveInvalidField("BirthDate");

    [Given(@"I have personal information with first name of (\d+) characters")]
    public void GivenIHavePersonalInformationWithFirstNameOfLength(int length)
    {
        context.HaveValidPersonalInformation();
        context.FirstName = new string('A', length);
    }

    [Given(@"I have personal information with last name of (\d+) characters")]
    public void GivenIHavePersonalInformationWithLastNameOfLength(int length)
    {
        context.HaveValidPersonalInformation();
        context.LastName = new string('A', length);
    }

    [Given(@"I have personal information with gender of (\d+) characters")]
    public void GivenIHavePersonalInformationWithGenderOfLength(int length)
    {
        context.HaveValidPersonalInformation();
        context.Gender = new string('A', length);
    }

    [Given(@"I have personal information with nationality of (\d+) characters")]
    public void GivenIHavePersonalInformationWithNationalityOfLength(int length)
    {
        context.HaveValidPersonalInformation();
        context.Nationality = new string('A', length);
    }

    [Given(@"I have personal information with occupation of (\d+) characters")]
    public void GivenIHavePersonalInformationWithOccupationOfLength(int length)
    {
        context.HaveValidPersonalInformation();
        context.Occupation = new string('A', length);
    }

    [When("I attempt to create personal info without gender")]
    public void WhenIAttemptToCreatePersonalInfoWithoutGender()
    {
        context.HaveValidPersonalInformation();
        context.Gender = null!;
        context.PersonalInfoResult = context.CreatePersonalInfo();
    }

    [When("I attempt to create personal info with whitespace-only gender")]
    public void WhenIAttemptToCreatePersonalInfoWithWhitespaceOnlyGender()
    {
        context.HaveValidPersonalInformation();
        context.Gender = "   ";
        context.PersonalInfoResult = context.CreatePersonalInfo();
    }

    [When(@"I create personal info with gender of (\d+) characters")]
    [When(@"I attempt to create personal info with gender of (\d+) characters")]
    public void WhenICreatePersonalInfoWithGenderOfCharacters(int length)
    {
        context.HaveValidPersonalInformation();
        context.Gender = new string('A', length);
        context.PersonalInfoResult = context.CreatePersonalInfo();
    }

    [When(@"I create personal info with gender ""([^""]*)""")]
    public void WhenICreatePersonalInfoWithGender(string gender)
    {
        context.HaveValidPersonalInformation();
        context.Gender = gender;
        context.PersonalInfoResult = context.CreatePersonalInfo();
    }

    [Then("I should be informed that gender is required")]
    public void ThenIShouldBeInformedThatGenderIsRequired() => context.PersonalInfoResult.ShouldHaveFailed().ShouldReport("Gender is required.");

    [Then("I should be informed that gender cannot exceed 64 characters")]
    public void ThenIShouldBeInformedThatGenderCannotExceed64Characters() => context.PersonalInfoResult.ShouldHaveFailed().ShouldReport("Gender cannot exceed 64 characters.");

    [Then(@"the gender should be ""([^""]*)""")]
    public void ThenTheGenderShouldBe(string expectedGender)
    {
        context.PersonalInfoResult.Value.Gender.ShouldBe(expectedGender);
    }

    [When("I attempt to create personal info without nationality")]
    public void WhenIAttemptToCreatePersonalInfoWithoutNationality()
    {
        context.HaveValidPersonalInformation();
        context.Nationality = null!;
        context.PersonalInfoResult = context.CreatePersonalInfo();
    }

    [When("I attempt to create personal info with whitespace-only nationality")]
    public void WhenIAttemptToCreatePersonalInfoWithWhitespaceOnlyNationality()
    {
        context.HaveValidPersonalInformation();
        context.Nationality = "   ";
        context.PersonalInfoResult = context.CreatePersonalInfo();
    }

    [When(@"I create personal info with nationality of (\d+) characters")]
    [When(@"I attempt to create personal info with nationality of (\d+) characters")]
    public void WhenICreatePersonalInfoWithNationalityOfCharacters(int length)
    {
        context.HaveValidPersonalInformation();
        context.Nationality = new string('A', length);
        context.PersonalInfoResult = context.CreatePersonalInfo();
    }

    [When(@"I create personal info with nationality ""([^""]*)""")]
    public void WhenICreatePersonalInfoWithNationality(string nationality)
    {
        context.HaveValidPersonalInformation();
        context.Nationality = nationality;
        context.PersonalInfoResult = context.CreatePersonalInfo();
    }

    [Then("I should be informed that nationality is required")]
    public void ThenIShouldBeInformedThatNationalityIsRequired() => context.PersonalInfoResult.ShouldHaveFailed().ShouldReport("Nationality is required.");

    [Then("I should be informed that nationality cannot exceed 128 characters")]
    public void ThenIShouldBeInformedThatNationalityCannotExceed128Characters() => context.PersonalInfoResult.ShouldHaveFailed().ShouldReport("Nationality cannot exceed 128 characters.");

    [Then(@"the nationality should be ""([^""]*)""")]
    public void ThenTheNationalityShouldBe(string expectedNationality)
    {
        context.PersonalInfoResult.Value.Nationality.ShouldBe(expectedNationality);
    }

    [When("I attempt to create personal info without occupation")]
    public void WhenIAttemptToCreatePersonalInfoWithoutOccupation()
    {
        context.HaveValidPersonalInformation();
        context.Occupation = null!;
        context.PersonalInfoResult = context.CreatePersonalInfo();
    }

    [When("I attempt to create personal info with whitespace-only occupation")]
    public void WhenIAttemptToCreatePersonalInfoWithWhitespaceOnlyOccupation()
    {
        context.HaveValidPersonalInformation();
        context.Occupation = "   ";
        context.PersonalInfoResult = context.CreatePersonalInfo();
    }

    [When(@"I create personal info with occupation of (\d+) characters")]
    [When(@"I attempt to create personal info with occupation of (\d+) characters")]
    public void WhenICreatePersonalInfoWithOccupationOfCharacters(int length)
    {
        context.HaveValidPersonalInformation();
        context.Occupation = new string('A', length);
        context.PersonalInfoResult = context.CreatePersonalInfo();
    }

    [When(@"I create personal info with occupation ""([^""]*)""")]
    public void WhenICreatePersonalInfoWithOccupation(string occupation)
    {
        context.HaveValidPersonalInformation();
        context.Occupation = occupation;
        context.PersonalInfoResult = context.CreatePersonalInfo();
    }

    [Then("I should be informed that occupation is required")]
    public void ThenIShouldBeInformedThatOccupationIsRequired() => context.PersonalInfoResult.ShouldHaveFailed().ShouldReport("Occupation is required.");

    [Then("I should be informed that occupation cannot exceed 128 characters")]
    public void ThenIShouldBeInformedThatOccupationCannotExceed128Characters() => context.PersonalInfoResult.ShouldHaveFailed().ShouldReport("Occupation cannot exceed 128 characters.");

    [Then(@"the occupation should be ""([^""]*)""")]
    public void ThenTheOccupationShouldBe(string expectedOccupation)
    {
        context.PersonalInfoResult.Value.Occupation.ShouldBe(expectedOccupation);
    }
}
