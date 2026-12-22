namespace ViajantesTurismo.Admin.Application.Tests.Steps.Customers;

[Binding]
public sealed class CustomerImportSteps(ImportContext context)
{
    [Given("I have a valid canonical CSV with {int} customer row")]
    [Given("I have a valid canonical CSV with {int} customer rows")]
    public void GivenIHaveAValidCanonicalCsvWithCustomerRows(int rowCount) => context.HaveCsv(ImportContext.BuildValidCsv(rowCount));

    [Given("I have a canonical CSV without the Email column header")]
    public void GivenIHaveACsvWithoutEmailColumn() => context.HaveCsv(ImportContext.BuildCsvWithoutEmailColumn());

    [Given("I have a canonical CSV with a blank Email value")]
    public void GivenIHaveACsvWithBlankEmailValue() => context.HaveCsv(ImportContext.BuildCsvWithBlankEmail());

    [Given("an existing customer with email {string}")]
    public void GivenAnExistingCustomerWithEmail(string email)
    {
        context.CustomerStore.SeedEmail(email);
    }

    [Given("an existing customer record with email {string} and first name {string}")]
    public void GivenAnExistingCustomerRecordWithEmailAndFirstName(string email, string firstName)
    {
        context.SeedExistingCustomerRecord(email, firstName);
    }

    [Given("I have a canonical CSV with duplicate email {string}")]
    public void GivenIHaveACanonicalCsvWithDuplicateEmail(string email) => context.HaveCsv(ImportContext.BuildCsvWithEmail(email));

    [Given("I have a canonical CSV with the following customer rows")]
    public void GivenIHaveACanonicalCsvWithTheFollowingCustomerRows(Table table)
    {
        ArgumentNullException.ThrowIfNull(table);
        context.HaveCsv(ImportContext.BuildCsvWithCustomerRows([.. table.Rows.Select(r => (FirstName: r["FirstName"], Email: r["Email"]))]));
    }

    [When("I run the import")]
    public async Task WhenIRunTheImport() => context.Result = (await context.Import()).ShouldBeSuccess();

    [When("I run the import in dry-run mode")]
    public async Task WhenIRunTheImportInDryRunMode()
    {
        context.DryRun = true;
        context.Result = (await context.Import()).ShouldBeSuccess();
    }

    [When("I run the import workflow pre-check")]
    public async Task WhenIRunTheImportWorkflowPreCheck()
    {
        var workflow = context.CreateWorkflowService();
        context.WorkflowResult = await workflow.Import(context.CsvContent, CancellationToken.None);
    }

    [When("I commit the import workflow with resolutions")]
    public async Task WhenICommitTheImportWorkflowWithResolutions(Table table)
    {
        ArgumentNullException.ThrowIfNull(table);
        var resolutions = table.Rows
            .ToDictionary(
                r => r["Email"],
                r => r["Decision"],
                StringComparer.OrdinalIgnoreCase);

        context.ConflictResolutions = resolutions;
        var workflow = context.CreateWorkflowService();
        context.WorkflowCommitResult = await workflow.Commit(context.CsvContent, resolutions, CancellationToken.None);
    }

    [When("I replace blank emails with generated valid emails and rerun the import")]
    public async Task WhenIReplaceBlankEmailsWithGeneratedValidEmailsAndRerunTheImport()
    {
        context.ReplaceBlankEmailsWithGeneratedValidEmails();
        context.Result = (await context.Import()).ShouldBeSuccess();
    }

    [Then("{int} customer should be imported successfully")]
    [Then("{int} customers should be imported successfully")]
    [Then("{int} customer success should be reported")]
    [Then("{int} customers success should be reported")]
    public void ThenCustomersShouldBeImportedSuccessfully(int expectedCount)
    {
        context.Result.ShouldNotBeNull();
        context.Result.Value.SuccessCount.ShouldBe(expectedCount);
    }

    [Then("{int} rows should have errors")]
    [Then("{int} row should have errors")]
    public void ThenRowsShouldHaveErrors(int expectedCount)
    {
        context.Result.ShouldNotBeNull();
        context.Result.Value.ErrorCount.ShouldBe(expectedCount);
    }

    [Then("no customers should exist in the store")]
    public void ThenNoCustomersShouldExistInTheStore()
    {
        context.CustomerStore.AllCustomers.ShouldBeEmpty();
    }

    [Then("{int} duplicate conflict should be surfaced")]
    [Then("{int} duplicate conflicts should be surfaced")]
    public void ThenDuplicateConflictsShouldBeSurfaced(int expectedCount)
    {
        context.WorkflowResult.ShouldNotBeNull();
        context.WorkflowResult.Conflicts.ShouldNotBeNull();
        context.WorkflowResult.Conflicts.Count.ShouldBe(expectedCount);
    }

    [Then("the duplicate conflict should contain email {string}")]
    public void ThenTheDuplicateConflictShouldContainEmail(string expectedEmail)
    {
        context.WorkflowResult.ShouldNotBeNull();
        context.WorkflowResult.Conflicts.ShouldNotBeNull();
        var conflict = context.WorkflowResult.Conflicts.ShouldHaveSingleItem();
        conflict.Email.ShouldBe(expectedEmail, StringComparer.OrdinalIgnoreCase);
    }

    [Then("import summary should report {int} created, {int} updated, {int} skipped, and {int} failed")]
    public void ThenImportSummaryShouldReportCreatedUpdatedSkippedAndFailed(
        int expectedCreated,
        int expectedUpdated,
        int expectedSkipped,
        int expectedFailed)
    {
        context.WorkflowCommitResult.ShouldNotBeNull();

        var updatedCount = context.ConflictResolutions.Values.Count(v =>
            v.Equals("overwrite", StringComparison.OrdinalIgnoreCase)
            || v.Equals("mixed", StringComparison.OrdinalIgnoreCase));
        var skippedCount = context.ConflictResolutions.Values.Count(v =>
            v.Equals("keep", StringComparison.OrdinalIgnoreCase));
        var createdCount = Math.Max(0, context.WorkflowCommitResult.SuccessCount - updatedCount);
        var failedCount = context.WorkflowCommitResult.ErrorCount;

        createdCount.ShouldBe(expectedCreated);
        updatedCount.ShouldBe(expectedUpdated);
        skippedCount.ShouldBe(expectedSkipped);
        failedCount.ShouldBe(expectedFailed);
    }

    [Then("customer with email {string} should have first name {string}")]
    public void ThenCustomerWithEmailShouldHaveFirstName(string email, string expectedFirstName) => context.GetCustomerByEmail(email).ShouldNotBeNull().PersonalInfo.FirstName.ShouldBe(expectedFirstName);

    [Then("customer with email {string} should exist in the store")]
    public void ThenCustomerWithEmailShouldExistInTheStore(string email) => context.GetCustomerByEmail(email).ShouldNotBeNull();

    [Then("imported customer with email {string} should have a stable identifier")]
    public void ThenImportedCustomerWithEmailShouldHaveAStableIdentifier(string email) => context.GetCustomerByEmail(email).ShouldNotBeNull().Id.ShouldNotBe(Guid.Empty);
}
