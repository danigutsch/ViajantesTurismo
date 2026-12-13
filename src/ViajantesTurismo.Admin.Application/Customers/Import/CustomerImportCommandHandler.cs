using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Import;
using ViajantesTurismo.Admin.Domain.Customers;

namespace ViajantesTurismo.Admin.Application.Customers.Import;

/// <summary>
/// Handles customer import execution: parses CSV, maps rows to domain entities, and persists.
/// </summary>
public sealed class CustomerImportCommandHandler(
    ICustomerStore customerStore,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<CustomerImportCommand, Result<ImportResult>>
{
    private enum ImportRowOutcome
    {
        Created,
        OverwriteQueued,
        Skipped,
        Error,
    }

    /// <summary>
    /// Parses the CSV content, maps valid rows to customers, and persists when not a dry run.
    /// </summary>
    /// <param name="command">Import command carrying CSV content and dry-run flag.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Aggregated import result counts.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="command"/> is null.</exception>
    public async ValueTask<Result<ImportResult>> Handle(
        CustomerImportCommand command,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ct.ThrowIfCancellationRequested();

        var today = command.Today ?? DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        var document = command.Document;
        if (document is null)
        {
            var documentResult = CsvDocument.Parse(command.CsvContent);
            if (documentResult.IsFailure)
            {
                return documentResult.ConvertError<CsvDocument, ImportResult>();
            }

            document = documentResult.Value;
        }

        var duplicateLineNumbers = new HashSet<int>(DuplicateDetector.FindDuplicateEmailLineNumbers(document));

        var decisions = new CustomerImportDecisions(document, command.ConflictResolutions);

        var customersToCreate = new List<Customer>();
        var customersToOverwrite = new List<CustomerOverwritePair>();
        var errorCount = 0;

        foreach (var (row, rowIndex) in document.Rows.Select((row, index) => (row, index)))
        {
            ct.ThrowIfCancellationRequested();
            var lineNumber = rowIndex + 2;
            if (duplicateLineNumbers.Contains(lineNumber))
            {
                errorCount++;
                continue;
            }

            var outcome = await ProcessImportRow(
                document,
                row,
                decisions,
                customersToCreate,
                customersToOverwrite,
                today,
                ct);

            if (outcome is ImportRowOutcome.Error)
            {
                errorCount++;
            }
        }

        await PersistImport(command, today, customersToCreate, customersToOverwrite, ct);

        return Result.Ok(new ImportResult(customersToCreate.Count + customersToOverwrite.Count, errorCount));
    }

    private async Task<ImportRowOutcome> ProcessImportRow(
        IImportDocument document,
        IImportRow row,
        CustomerImportDecisions decisions,
        List<Customer> customersToCreate,
        List<CustomerOverwritePair> customersToOverwrite,
        DateOnly today,
        CancellationToken ct)
    {
        var customerResult = RowToCustomerMapper.MapCustomer(document, row, today);
        if (customerResult.IsFailure)
        {
            return ImportRowOutcome.Error;
        }

        var customer = customerResult.Value;
        if (!await customerStore.EmailExists(customer.ContactInfo.Email.Value, ct))
        {
            if (decisions.SkipsNewCustomer(customer.ContactInfo.Email.Value))
            {
                return ImportRowOutcome.Skipped;
            }

            customersToCreate.Add(customer);
            return ImportRowOutcome.Created;
        }

        return await ResolveExistingCustomer(customer, decisions, customersToOverwrite, ct);
    }

    private async Task<ImportRowOutcome> ResolveExistingCustomer(
        Customer customer,
        CustomerImportDecisions decisions,
        List<CustomerOverwritePair> customersToOverwrite,
        CancellationToken ct)
    {
        var resolution = decisions.Find(customer.ContactInfo.Email.Value);
        if (resolution is null)
        {
            return ImportRowOutcome.Error;
        }

        if (resolution is ConflictResolution.Keep)
        {
            return ImportRowOutcome.Skipped;
        }

        var existingCustomer = await customerStore.GetByEmail(customer.ContactInfo.Email.Value, ct);
        if (existingCustomer is null)
        {
            return ImportRowOutcome.Error;
        }

        customersToOverwrite.Add(new CustomerOverwritePair(existingCustomer, customer));
        return ImportRowOutcome.OverwriteQueued;
    }

    private async Task PersistImport(
        CustomerImportCommand command,
        DateOnly today,
        List<Customer> customersToCreate,
        List<CustomerOverwritePair> customersToOverwrite,
        CancellationToken ct)
    {
        if (command.DryRun || (customersToCreate.Count == 0 && customersToOverwrite.Count == 0))
        {
            return;
        }

        ct.ThrowIfCancellationRequested();

        foreach (var customer in customersToCreate)
        {
            customerStore.Add(customer);
        }

        foreach (var pair in customersToOverwrite)
        {
            ApplyOverwrite(pair.ExistingCustomer, pair.IncomingCustomer, today);
        }

        ct.ThrowIfCancellationRequested();
        await unitOfWork.SaveEntities(ct);
    }

    private static void ApplyOverwrite(Customer existingCustomer, Customer incomingCustomer, DateOnly today)
    {
        var revisionResult = existingCustomer.Revise(CustomerMapper.MapToDefinition(incomingCustomer), today);
        if (revisionResult.IsFailure)
        {
            throw new InvalidOperationException(
                $"Customer {existingCustomer.Id} could not be revised from an already validated import row.");
        }
    }
}
