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
    private static readonly DateTime ValidBirthDate = new(1990, 5, 15, 0, 0, 0, DateTimeKind.Utc);

    [Given("I have valid personal information")]
    public void GivenIHaveValidPersonalInformation()
    {
        context.FirstName = "John";
        context.LastName = "Smith";
        context.Gender = "Male";
        context.BirthDate = ValidBirthDate;
        context.Nationality = "American";
        context.Occupation = "Software Engineer";
    }

    [When("I create the personal info")]
    public void WhenICreateThePersonalInfo()
    {
        context.PersonalInfoResult = PersonalInfo.Create(
            context.FirstName,
            context.LastName,
            context.Gender,
            DateOnly.FromDateTime(context.BirthDate),
            context.Nationality,
            context.Occupation,
            DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime));
    }

    [Then("the creation should succeed")]
    public void ThenTheCreationShouldSucceed()
    {
        context.PersonalInfoResult.IsSuccess.ShouldBeTrue(context.PersonalInfoResult.ErrorDetails?.Detail ?? "Result failed");
    }

    [Then("the personal info should be successfully created")]
    public void ThenThePersonalInfoShouldBeSuccessfullyCreated()
    {
        context.PersonalInfoResult.IsSuccess.ShouldBeTrue(context.PersonalInfoResult.ErrorDetails?.Detail ?? "Result failed");
    }

    [When(@"I attempt to create personal info with first name ""(.*)""")]
    public void WhenIAttemptToCreatePersonalInfoWithFirstName(string firstName)
    {
        context.FirstName = firstName;
        context.LastName = "Smith";
        context.Gender = "Male";
        context.BirthDate = ValidBirthDate;
        context.Nationality = "American";
        context.Occupation = "Software Engineer";
        WhenICreateThePersonalInfo();
    }

    [When("I attempt to create personal info with null first name")]
    public void WhenIAttemptToCreatePersonalInfoWithNullFirstName()
    {
        context.FirstName = null!;
        context.LastName = "Smith";
        context.Gender = "Male";
        context.BirthDate = ValidBirthDate;
        context.Nationality = "American";
        context.Occupation = "Software Engineer";
        WhenICreateThePersonalInfo();
    }

    [When(@"I attempt to create personal info with first name of (\d+) characters")]
    public void WhenIAttemptToCreatePersonalInfoWithFirstNameOfCharacters(int characterCount)
    {
        context.FirstName = new string('A', characterCount);
        context.LastName = "Smith";
        context.Gender = "Male";
        context.BirthDate = ValidBirthDate;
        context.Nationality = "American";
        context.Occupation = "Software Engineer";
        WhenICreateThePersonalInfo();
    }

    [When(@"I create personal info with first name ""(.*)""")]
    public void WhenICreatePersonalInfoWithFirstName(string firstName)
    {
        WhenIAttemptToCreatePersonalInfoWithFirstName(firstName);
    }

    [When(@"I create personal info with first name of (\d+) characters")]
    public void WhenICreatePersonalInfoWithFirstNameOfCharacters(int characterCount)
    {
        WhenICreatePersonalInfoWithFirstName(new string('A', characterCount));
    }

    [Then("I should not be able to create the personal info")]
    public void ThenIShouldNotBeAbleToCreateThePersonalInfo()
    {
        context.PersonalInfoResult.IsFailure.ShouldBeTrue("Expected personal info creation to fail, but it succeeded.");
    }

    [Then("I should be informed that first name is required")]
    public void ThenIShouldBeInformedThatFirstNameIsRequired()
    {
        context.PersonalInfoResult.IsFailure.ShouldBeTrue();
        var assertionTarget1 = context.PersonalInfoResult.ErrorDetails?.ValidationErrors?.ContainsKey("FirstName") ?? false;
        assertionTarget1.ShouldBeTrue("Expected validation error for FirstName");
    }

    [Then(@"I should be informed that first name cannot exceed (\d+) characters")]
    public void ThenIShouldBeInformedThatFirstNameCannotExceedCharacters(int maxLength)
    {
        context.PersonalInfoResult.IsFailure.ShouldBeTrue();
        var assertionTarget2 = context.PersonalInfoResult.ErrorDetails?.ValidationErrors?.ContainsKey("FirstName") ?? false;
        assertionTarget2.ShouldBeTrue("Expected validation error for FirstName");
        var expected = maxLength.ToString(CultureInfo.InvariantCulture);
        var messages = context.PersonalInfoResult.ErrorDetails?.ValidationErrors?["FirstName"] ?? [];
        messages.ShouldContain(m => m.Contains(expected, StringComparison.Ordinal));
    }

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
    public void ThenTheCreationShouldFail()
    {
        context.PersonalInfoResult.IsFailure.ShouldBeTrue("Expected failure but got success");
    }

    [Then(@"the error should be ""(.*)""")]
    public void ThenTheErrorShouldBe(string expectedError)
    {
        context.PersonalInfoResult.IsFailure.ShouldBeTrue("Expected failure but got success");

        var errors = context.PersonalInfoResult.ErrorDetails?.ValidationErrors;
        var allErrors = errors?.Values.SelectMany(e => e).ToList() ?? [];

        allErrors.ShouldContain(expectedError);
    }

    [Given(@"I have personal information with first name ""(.*)""")]
    public void GivenIHavePersonalInformationWithFirstName(string firstName)
    {
        context.FirstName = firstName;
        context.LastName = "Smith";
        context.Gender = "Male";
        context.BirthDate = ValidBirthDate;
        context.Nationality = "American";
        context.Occupation = "Software Engineer";
    }

    [Given("I have personal information with null first name")]
    public void GivenIHavePersonalInformationWithNullFirstName()
    {
        context.FirstName = null!;
        context.LastName = "Smith";
        context.Gender = "Male";
        context.BirthDate = ValidBirthDate;
        context.Nationality = "American";
        context.Occupation = "Software Engineer";
    }

    [Given(@"I have personal information with last name ""(.*)""")]
    public void GivenIHavePersonalInformationWithLastName(string lastName)
    {
        context.FirstName = "John";
        context.LastName = lastName;
        context.Gender = "Male";
        context.BirthDate = ValidBirthDate;
        context.Nationality = "American";
        context.Occupation = "Software Engineer";
    }

    [Given("I have personal information with null last name")]
    public void GivenIHavePersonalInformationWithNullLastName()
    {
        context.FirstName = "John";
        context.LastName = null!;
        context.Gender = "Male";
        context.BirthDate = ValidBirthDate;
        context.Nationality = "American";
        context.Occupation = "Software Engineer";
    }

    [When("I attempt to create personal info with null last name")]
    public void WhenIAttemptToCreatePersonalInfoWithNullLastName()
    {
        context.FirstName = "John";
        context.LastName = null!;
        context.Gender = "Male";
        context.BirthDate = ValidBirthDate;
        context.Nationality = "American";
        context.Occupation = "Software Engineer";
        WhenICreateThePersonalInfo();
    }

    [When(@"I attempt to create personal info with last name ""(.*)""")]
    public void WhenIAttemptToCreatePersonalInfoWithLastName(string lastName)
    {
        context.FirstName = "John";
        context.LastName = lastName;
        context.Gender = "Male";
        context.BirthDate = ValidBirthDate;
        context.Nationality = "American";
        context.Occupation = "Software Engineer";
        WhenICreateThePersonalInfo();
    }

    [When(@"I attempt to create personal info with last name of (\d+) characters")]
    public void WhenIAttemptToCreatePersonalInfoWithLastNameOfCharacters(int characterCount)
    {
        context.FirstName = "John";
        context.LastName = new string('B', characterCount);
        context.Gender = "Male";
        context.BirthDate = ValidBirthDate;
        context.Nationality = "American";
        context.Occupation = "Software Engineer";
        WhenICreateThePersonalInfo();
    }

    [When(@"I create personal info with last name ""(.*)""")]
    public void WhenICreatePersonalInfoWithLastName(string lastName)
    {
        WhenIAttemptToCreatePersonalInfoWithLastName(lastName);
    }

    [When(@"I create personal info with last name of (\d+) characters")]
    public void WhenICreatePersonalInfoWithLastNameOfCharacters(int characterCount)
    {
        WhenICreatePersonalInfoWithLastName(new string('B', characterCount));
    }

    [Then("I should be informed that last name is required")]
    public void ThenIShouldBeInformedThatLastNameIsRequired()
    {
        context.PersonalInfoResult.IsFailure.ShouldBeTrue();
        var assertionTarget3 = context.PersonalInfoResult.ErrorDetails?.ValidationErrors?.ContainsKey("LastName") ?? false;
        assertionTarget3.ShouldBeTrue("Expected validation error for LastName");
    }

    [Then(@"I should be informed that last name cannot exceed (\d+) characters")]
    public void ThenIShouldBeInformedThatLastNameCannotExceedCharacters(int maxLength)
    {
        context.PersonalInfoResult.IsFailure.ShouldBeTrue();
        var assertionTarget4 = context.PersonalInfoResult.ErrorDetails?.ValidationErrors?.ContainsKey("LastName") ?? false;
        assertionTarget4.ShouldBeTrue("Expected validation error for LastName");
        var expected = maxLength.ToString(CultureInfo.InvariantCulture);
        var messages = context.PersonalInfoResult.ErrorDetails?.ValidationErrors?["LastName"] ?? [];
        messages.ShouldContain(m => m.Contains(expected, StringComparison.Ordinal));
    }

    [Given(@"I have personal information with gender ""(.*)""")]
    public void GivenIHavePersonalInformationWithGender(string gender)
    {
        context.FirstName = "John";
        context.LastName = "Smith";
        context.Gender = gender;
        context.BirthDate = ValidBirthDate;
        context.Nationality = "American";
        context.Occupation = "Software Engineer";
    }

    [Given("I have personal information with null gender")]
    public void GivenIHavePersonalInformationWithNullGender()
    {
        context.FirstName = "John";
        context.LastName = "Smith";
        context.Gender = null!;
        context.BirthDate = ValidBirthDate;
        context.Nationality = "American";
        context.Occupation = "Software Engineer";
    }

    [Given(@"I have personal information with nationality ""(.*)""")]
    public void GivenIHavePersonalInformationWithNationality(string nationality)
    {
        context.FirstName = "John";
        context.LastName = "Smith";
        context.Gender = "Male";
        context.BirthDate = ValidBirthDate;
        context.Nationality = nationality;
        context.Occupation = "Software Engineer";
    }

    [Given("I have personal information with null nationality")]
    public void GivenIHavePersonalInformationWithNullNationality()
    {
        context.FirstName = "John";
        context.LastName = "Smith";
        context.Gender = "Male";
        context.BirthDate = ValidBirthDate;
        context.Nationality = null!;
        context.Occupation = "Software Engineer";
    }

    [Given(@"I have personal information with occupation ""(.*)""")]
    public void GivenIHavePersonalInformationWithOccupation(string occupation)
    {
        context.FirstName = "John";
        context.LastName = "Smith";
        context.Gender = "Male";
        context.BirthDate = ValidBirthDate;
        context.Nationality = "American";
        context.Occupation = occupation;
    }

    [Given("I have personal information with null occupation")]
    public void GivenIHavePersonalInformationWithNullOccupation()
    {
        context.FirstName = "John";
        context.LastName = "Smith";
        context.Gender = "Male";
        context.BirthDate = ValidBirthDate;
        context.Nationality = "American";
        context.Occupation = null!;
    }

    [Given("I have personal information with birth date in the future")]
    public void GivenIHavePersonalInformationWithBirthDateInTheFuture()
    {
        context.FirstName = "John";
        context.LastName = "Smith";
        context.Gender = "Male";
        context.BirthDate = TimeProvider.System.GetUtcNow().UtcDateTime.Date.AddDays(1);
        context.Nationality = "American";
        context.Occupation = "Software Engineer";
    }

    [Given("I have personal information with birth date today")]
    public void GivenIHavePersonalInformationWithBirthDateToday()
    {
        context.FirstName = "John";
        context.LastName = "Smith";
        context.Gender = "Male";
        context.BirthDate = TimeProvider.System.GetUtcNow().UtcDateTime.Date;
        context.Nationality = "American";
        context.Occupation = "Software Engineer";
    }

    [Given("I have personal information with birth date one day in the future")]
    public void GivenIHavePersonalInformationWithBirthDateOneDayInTheFuture()
    {
        GivenIHavePersonalInformationWithBirthDateInTheFuture();
    }

    [Given("I have personal information with birth date one day in the past")]
    public void GivenIHavePersonalInformationWithBirthDateOneDayInThePast()
    {
        context.FirstName = "John";
        context.LastName = "Smith";
        context.Gender = "Male";
        context.BirthDate = TimeProvider.System.GetUtcNow().UtcDateTime.Date.AddDays(-1);
        context.Nationality = "American";
        context.Occupation = "Software Engineer";
    }

    [Given(@"I have personal information with birth date (\d+) years ago")]
    public void GivenIHavePersonalInformationWithBirthDateYearsAgo(int years)
    {
        context.FirstName = "John";
        context.LastName = "Smith";
        context.Gender = "Male";
        context.BirthDate = TimeProvider.System.GetUtcNow().UtcDateTime.Date.AddYears(-years);
        context.Nationality = "American";
        context.Occupation = "Software Engineer";
    }

    [When("I attempt to create personal info with birth date in the future")]
    public void WhenIAttemptToCreatePersonalInfoWithBirthDateInTheFuture()
    {
        context.FirstName = "John";
        context.LastName = "Smith";
        context.Gender = "Male";
        context.BirthDate = TimeProvider.System.GetUtcNow().UtcDateTime.Date.AddDays(1);
        context.Nationality = "American";
        context.Occupation = "Software Engineer";
        WhenICreateThePersonalInfo();
    }

    [When("I attempt to create personal info with birth date one day in the future")]
    public void WhenIAttemptToCreatePersonalInfoWithBirthDateOneDayInTheFuture()
    {
        WhenIAttemptToCreatePersonalInfoWithBirthDateInTheFuture();
    }

    [When("I create personal info with birth date today")]
    public void WhenICreatePersonalInfoWithBirthDateToday()
    {
        context.FirstName = "John";
        context.LastName = "Smith";
        context.Gender = "Male";
        context.BirthDate = TimeProvider.System.GetUtcNow().UtcDateTime.Date;
        context.Nationality = "American";
        context.Occupation = "Software Engineer";
        WhenICreateThePersonalInfo();
    }

    [When("I create personal info with birth date one day in the past")]
    public void WhenICreatePersonalInfoWithBirthDateOneDayInThePast()
    {
        context.FirstName = "John";
        context.LastName = "Smith";
        context.Gender = "Male";
        context.BirthDate = TimeProvider.System.GetUtcNow().UtcDateTime.Date.AddDays(-1);
        context.Nationality = "American";
        context.Occupation = "Software Engineer";
        WhenICreateThePersonalInfo();
    }

    [When(@"I create personal info with birth date (\d+) years ago")]
    public void WhenICreatePersonalInfoWithBirthDateYearsAgo(int years)
    {
        context.FirstName = "John";
        context.LastName = "Smith";
        context.Gender = "Male";
        context.BirthDate = TimeProvider.System.GetUtcNow().UtcDateTime.Date.AddYears(-years);
        context.Nationality = "American";
        context.Occupation = "Software Engineer";
        WhenICreateThePersonalInfo();
    }

    [Then("I should be informed that birth date cannot be in the future")]
    public void ThenIShouldBeInformedThatBirthDateCannotBeInTheFuture()
    {
        context.PersonalInfoResult.IsFailure.ShouldBeTrue();
        var assertionTarget5 = context.PersonalInfoResult.ErrorDetails?.ValidationErrors?.ContainsKey("BirthDate") ?? false;
        assertionTarget5.ShouldBeTrue("Expected validation error for BirthDate");
    }

    [Given(@"I have personal information with first name of (\d+) characters")]
    public void GivenIHavePersonalInformationWithFirstNameOfLength(int length)
    {
        context.FirstName = new string('A', length);
        context.LastName = "Smith";
        context.Gender = "Male";
        context.BirthDate = ValidBirthDate;
        context.Nationality = "American";
        context.Occupation = "Software Engineer";
    }

    [Given(@"I have personal information with last name of (\d+) characters")]
    public void GivenIHavePersonalInformationWithLastNameOfLength(int length)
    {
        context.FirstName = "John";
        context.LastName = new string('A', length);
        context.Gender = "Male";
        context.BirthDate = ValidBirthDate;
        context.Nationality = "American";
        context.Occupation = "Software Engineer";
    }

    [Given(@"I have personal information with gender of (\d+) characters")]
    public void GivenIHavePersonalInformationWithGenderOfLength(int length)
    {
        context.FirstName = "John";
        context.LastName = "Smith";
        context.Gender = new string('A', length);
        context.BirthDate = ValidBirthDate;
        context.Nationality = "American";
        context.Occupation = "Software Engineer";
    }

    [Given(@"I have personal information with nationality of (\d+) characters")]
    public void GivenIHavePersonalInformationWithNationalityOfLength(int length)
    {
        context.FirstName = "John";
        context.LastName = "Smith";
        context.Gender = "Male";
        context.BirthDate = ValidBirthDate;
        context.Nationality = new string('A', length);
        context.Occupation = "Software Engineer";
    }

    [Given(@"I have personal information with occupation of (\d+) characters")]
    public void GivenIHavePersonalInformationWithOccupationOfLength(int length)
    {
        context.FirstName = "John";
        context.LastName = "Smith";
        context.Gender = "Male";
        context.BirthDate = ValidBirthDate;
        context.Nationality = "American";
        context.Occupation = new string('A', length);
    }

    [When("I attempt to create personal info without gender")]
    public void WhenIAttemptToCreatePersonalInfoWithoutGender()
    {
        context.PersonalInfoResult = PersonalInfo.Create(
            "John",
            "Smith",
            null!,
            DateOnly.FromDateTime(ValidBirthDate),
            "American",
            "Software Engineer",
            DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime)
        );
    }

    [When("I attempt to create personal info with whitespace-only gender")]
    public void WhenIAttemptToCreatePersonalInfoWithWhitespaceOnlyGender()
    {
        context.PersonalInfoResult = PersonalInfo.Create(
            "John",
            "Smith",
            "   ",
            DateOnly.FromDateTime(ValidBirthDate),
            "American",
            "Software Engineer",
            DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime)
        );
    }

    [When(@"I create personal info with gender of (\d+) characters")]
    public void WhenICreatePersonalInfoWithGenderOfCharacters(int length)
    {
        context.PersonalInfoResult = PersonalInfo.Create(
            "John",
            "Smith",
            new string('A', length),
            DateOnly.FromDateTime(ValidBirthDate),
            "American",
            "Software Engineer",
            DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime)
        );
    }

    [When(@"I attempt to create personal info with gender of (\d+) characters")]
    public void WhenIAttemptToCreatePersonalInfoWithGenderOfCharacters(int length)
    {
        context.PersonalInfoResult = PersonalInfo.Create(
            "John",
            "Smith",
            new string('A', length),
            DateOnly.FromDateTime(ValidBirthDate),
            "American",
            "Software Engineer",
            DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime)
        );
    }

    [When(@"I create personal info with gender ""([^""]*)""")]
    public void WhenICreatePersonalInfoWithGender(string gender)
    {
        context.PersonalInfoResult = PersonalInfo.Create(
            "John",
            "Smith",
            gender,
            DateOnly.FromDateTime(ValidBirthDate),
            "American",
            "Software Engineer",
            DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime)
        );
    }

    [Then("I should be informed that gender is required")]
    public void ThenIShouldBeInformedThatGenderIsRequired()
    {
        context.PersonalInfoResult.IsFailure.ShouldBeTrue("Expected failure but got success");
        var errors = context.PersonalInfoResult.ErrorDetails?.ValidationErrors;
        var allErrors = errors?.Values.SelectMany(e => e).ToList() ?? [];
        allErrors.ShouldContain("Gender is required.");
    }

    [Then("I should be informed that gender cannot exceed 64 characters")]
    public void ThenIShouldBeInformedThatGenderCannotExceed64Characters()
    {
        context.PersonalInfoResult.IsFailure.ShouldBeTrue("Expected failure but got success");
        var errors = context.PersonalInfoResult.ErrorDetails?.ValidationErrors;
        var allErrors = errors?.Values.SelectMany(e => e).ToList() ?? [];
        allErrors.ShouldContain("Gender cannot exceed 64 characters.");
    }

    [Then(@"the gender should be ""([^""]*)""")]
    public void ThenTheGenderShouldBe(string expectedGender)
    {
        context.PersonalInfoResult.Value.Gender.ShouldBe(expectedGender);
    }

    [When("I attempt to create personal info without nationality")]
    public void WhenIAttemptToCreatePersonalInfoWithoutNationality()
    {
        context.PersonalInfoResult = PersonalInfo.Create(
            "John",
            "Smith",
            "Male",
            DateOnly.FromDateTime(ValidBirthDate),
            null!,
            "Software Engineer",
            DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime)
        );
    }

    [When("I attempt to create personal info with whitespace-only nationality")]
    public void WhenIAttemptToCreatePersonalInfoWithWhitespaceOnlyNationality()
    {
        context.PersonalInfoResult = PersonalInfo.Create(
            "John",
            "Smith",
            "Male",
            DateOnly.FromDateTime(ValidBirthDate),
            "   ",
            "Software Engineer",
            DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime)
        );
    }

    [When(@"I create personal info with nationality of (\d+) characters")]
    public void WhenICreatePersonalInfoWithNationalityOfCharacters(int length)
    {
        context.PersonalInfoResult = PersonalInfo.Create(
            "John",
            "Smith",
            "Male",
            DateOnly.FromDateTime(ValidBirthDate),
            new string('A', length),
            "Software Engineer",
            DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime)
        );
    }

    [When(@"I attempt to create personal info with nationality of (\d+) characters")]
    public void WhenIAttemptToCreatePersonalInfoWithNationalityOfCharacters(int length)
    {
        context.PersonalInfoResult = PersonalInfo.Create(
            "John",
            "Smith",
            "Male",
            DateOnly.FromDateTime(ValidBirthDate),
            new string('A', length),
            "Software Engineer",
            DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime)
        );
    }

    [When(@"I create personal info with nationality ""([^""]*)""")]
    public void WhenICreatePersonalInfoWithNationality(string nationality)
    {
        context.PersonalInfoResult = PersonalInfo.Create(
            "John",
            "Smith",
            "Male",
            DateOnly.FromDateTime(ValidBirthDate),
            nationality,
            "Software Engineer",
            DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime)
        );
    }

    [Then("I should be informed that nationality is required")]
    public void ThenIShouldBeInformedThatNationalityIsRequired()
    {
        context.PersonalInfoResult.IsFailure.ShouldBeTrue("Expected failure but got success");
        var errors = context.PersonalInfoResult.ErrorDetails?.ValidationErrors;
        var allErrors = errors?.Values.SelectMany(e => e).ToList() ?? [];
        allErrors.ShouldContain("Nationality is required.");
    }

    [Then("I should be informed that nationality cannot exceed 128 characters")]
    public void ThenIShouldBeInformedThatNationalityCannotExceed128Characters()
    {
        context.PersonalInfoResult.IsFailure.ShouldBeTrue("Expected failure but got success");
        var errors = context.PersonalInfoResult.ErrorDetails?.ValidationErrors;
        var allErrors = errors?.Values.SelectMany(e => e).ToList() ?? [];
        allErrors.ShouldContain("Nationality cannot exceed 128 characters.");
    }

    [Then(@"the nationality should be ""([^""]*)""")]
    public void ThenTheNationalityShouldBe(string expectedNationality)
    {
        context.PersonalInfoResult.Value.Nationality.ShouldBe(expectedNationality);
    }

    [When("I attempt to create personal info without occupation")]
    public void WhenIAttemptToCreatePersonalInfoWithoutOccupation()
    {
        context.PersonalInfoResult = PersonalInfo.Create(
            "John",
            "Smith",
            "Male",
            DateOnly.FromDateTime(ValidBirthDate),
            "American",
            null!,
            DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime)
        );
    }

    [When("I attempt to create personal info with whitespace-only occupation")]
    public void WhenIAttemptToCreatePersonalInfoWithWhitespaceOnlyOccupation()
    {
        context.PersonalInfoResult = PersonalInfo.Create(
            "John",
            "Smith",
            "Male",
            DateOnly.FromDateTime(ValidBirthDate),
            "American",
            "   ",
            DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime)
        );
    }

    [When(@"I create personal info with occupation of (\d+) characters")]
    public void WhenICreatePersonalInfoWithOccupationOfCharacters(int length)
    {
        context.PersonalInfoResult = PersonalInfo.Create(
            "John",
            "Smith",
            "Male",
            DateOnly.FromDateTime(ValidBirthDate),
            "American",
            new string('A', length),
            DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime)
        );
    }

    [When(@"I attempt to create personal info with occupation of (\d+) characters")]
    public void WhenIAttemptToCreatePersonalInfoWithOccupationOfCharacters(int length)
    {
        context.PersonalInfoResult = PersonalInfo.Create(
            "John",
            "Smith",
            "Male",
            DateOnly.FromDateTime(ValidBirthDate),
            "American",
            new string('A', length),
            DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime)
        );
    }

    [When(@"I create personal info with occupation ""([^""]*)""")]
    public void WhenICreatePersonalInfoWithOccupation(string occupation)
    {
        context.PersonalInfoResult = PersonalInfo.Create(
            "John",
            "Smith",
            "Male",
            DateOnly.FromDateTime(ValidBirthDate),
            "American",
            occupation,
            DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime)
        );
    }

    [Then("I should be informed that occupation is required")]
    public void ThenIShouldBeInformedThatOccupationIsRequired()
    {
        context.PersonalInfoResult.IsFailure.ShouldBeTrue("Expected failure but got success");
        var errors = context.PersonalInfoResult.ErrorDetails?.ValidationErrors;
        var allErrors = errors?.Values.SelectMany(e => e).ToList() ?? [];
        allErrors.ShouldContain("Occupation is required.");
    }

    [Then("I should be informed that occupation cannot exceed 128 characters")]
    public void ThenIShouldBeInformedThatOccupationCannotExceed128Characters()
    {
        context.PersonalInfoResult.IsFailure.ShouldBeTrue("Expected failure but got success");
        var errors = context.PersonalInfoResult.ErrorDetails?.ValidationErrors;
        var allErrors = errors?.Values.SelectMany(e => e).ToList() ?? [];
        allErrors.ShouldContain("Occupation cannot exceed 128 characters.");
    }

    [Then(@"the occupation should be ""([^""]*)""")]
    public void ThenTheOccupationShouldBe(string expectedOccupation)
    {
        context.PersonalInfoResult.Value.Occupation.ShouldBe(expectedOccupation);
    }
}
