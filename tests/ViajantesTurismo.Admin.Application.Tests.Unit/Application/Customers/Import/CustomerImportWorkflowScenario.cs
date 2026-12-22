using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Customers.Import;
using ViajantesTurismo.Admin.Application.Import;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Domain.Customers;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Customers.Import;

/// <summary>Wires an import workflow service over a fake customer store, in a named starting state.</summary>
internal sealed class CustomerImportWorkflowScenario
{
    /// <summary>The CSV header row of the customer import format.</summary>
    public const string CsvHeaders =
        "FirstName,LastName,Gender,BirthDate,Nationality,Occupation,NationalId,IdNationality," +
        "Email,Mobile,Street,Neighborhood,PostalCode,City,State,Country," +
        "WeightKg,HeightCentimeters,BikeType,RoomType,BedType,EmergencyContactName,EmergencyContactMobile";

    /// <summary>Creates a workflow over an empty customer store.</summary>
    public CustomerImportWorkflowScenario()
        : this(new FakeCustomerStore())
    {
    }

    private CustomerImportWorkflowScenario(
        FakeCustomerStore store,
        ICustomerStore? seenStore = null,
        IUnitOfWork? unitOfWork = null,
        TimeProvider? clock = null,
        Func<CustomerImportCommandHandler, Func<CustomerImportCommand, CancellationToken, ValueTask<Result<ImportResult>>>>? dispatch = null)
    {
        Store = store;
        var customers = seenStore ?? store;
        var time = clock ?? TimeProvider.System;
        var handler = new CustomerImportCommandHandler(customers, unitOfWork ?? new FakeUnitOfWork(), time);
        var send = dispatch is null ? handler.Handle : dispatch(handler);
        Service = new CustomerImportWorkflowService(customers, new CustomerImportConflictDetector(customers), new CustomerImportTestSender(send), time);
    }

    /// <summary>Gets the fake customer store behind the workflow.</summary>
    public FakeCustomerStore Store
    {
        get;
    }

    /// <summary>Gets the import workflow service under test.</summary>
    public CustomerImportWorkflowService Service
    {
        get;
    }

    /// <summary>Creates a workflow whose store already holds a customer with the email.</summary>
    public static CustomerImportWorkflowScenario WithSeededEmail(string email) => new(new FakeCustomerStore([email]));

    /// <summary>Creates a workflow that has already imported one customer.</summary>
    public static async Task<CustomerImportWorkflowScenario> WithImported(string firstName, string lastName, string email)
    {
        var scenario = new CustomerImportWorkflowScenario();
        await scenario.Service.Import(CsvFor(firstName, lastName, email), TestContext.Current.CancellationToken);
        return scenario;
    }

    /// <summary>Creates a workflow that takes the current date from the clock.</summary>
    public static CustomerImportWorkflowScenario At(TimeProvider clock) => new(new FakeCustomerStore(), clock: clock);

    /// <summary>Creates a workflow whose import command is answered with the failure.</summary>
    public static CustomerImportWorkflowScenario DispatchingFailure(Result<ImportResult> failure) =>
        new(new FakeCustomerStore(), dispatch: _ => (_, _) => ValueTask.FromResult(failure));

    /// <summary>Creates a workflow in which another writer stores the email while the import saves.</summary>
    /// <param name="email">The email the competing writer stores.</param>
    /// <param name="wrapStore">Replaces the store the workflow sees.</param>
    public static CustomerImportWorkflowScenario WithConcurrentInsertOf(string email, Func<FakeCustomerStore, ICustomerStore>? wrapStore = null)
    {
        var store = new FakeCustomerStore();
        return new(store, wrapStore?.Invoke(store), new ConcurrentCustomerEmailConflictUnitOfWork(store, email), dispatch: CustomerImportPipeline.Around);
    }

    /// <summary>Creates a workflow in which saving hits a duplicate email whose competing record is rolled back.</summary>
    public static CustomerImportWorkflowScenario WithRolledBackEmailConflict()
    {
        var store = new FakeCustomerStore();
        return new(store, unitOfWork: new RolledBackCustomerEmailConflictUnitOfWork(store), dispatch: CustomerImportPipeline.Around);
    }

    /// <summary>Creates a workflow that reads customers through a decorator of the store.</summary>
    public static CustomerImportWorkflowScenario Reading(Func<FakeCustomerStore, ICustomerStore> wrapStore)
    {
        var store = new FakeCustomerStore();
        return new(store, wrapStore(store));
    }

    /// <summary>Builds CSV content from the header row followed by the given rows.</summary>
    public static string Csv(params string[] rows) => CsvHeaders + "\n" + string.Join('\n', rows);

    /// <summary>Builds CSV content holding one valid row for the traveler.</summary>
    public static string CsvFor(string firstName, string lastName, string email) =>
        Csv(CustomerImportWorkflowCsvRows.Build(firstName, lastName, email));
}
