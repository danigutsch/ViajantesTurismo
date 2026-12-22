using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Application.Customers.Import;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Customers.Import;

/// <summary>Wires the import command handler over fakes, in a named starting state.</summary>
internal sealed class CustomerImportHandlerScenario
{
    private CustomerImportHandlerScenario(FakeCustomerStore store, ICustomerStore? seenStore = null)
    {
        Store = store;
        Handler = new CustomerImportCommandHandler(seenStore ?? store, UnitOfWork, TimeProvider.System);
    }

    /// <summary>Gets the fake customer store behind the handler.</summary>
    public FakeCustomerStore Store
    {
        get;
    }

    /// <summary>Gets the unit of work the handler saves through.</summary>
    public FakeUnitOfWork UnitOfWork { get; } = new();

    /// <summary>Gets the handler under test.</summary>
    public CustomerImportCommandHandler Handler
    {
        get;
    }

    /// <summary>Creates a handler over an empty customer store.</summary>
    public static CustomerImportHandlerScenario Empty() => new(new FakeCustomerStore());

    /// <summary>Creates a handler whose store already holds a customer with the email.</summary>
    public static CustomerImportHandlerScenario WithSeededEmail(string email) => new(new FakeCustomerStore([email]));

    /// <summary>Creates a handler that has already imported one customer.</summary>
    public static async Task<CustomerImportHandlerScenario> WithImported(string firstName, string lastName, string email)
    {
        var scenario = Empty();
        var csv = CustomerImportWorkflowScenario.CsvFor(firstName, lastName, email);
        var imported = await scenario.Handler.Handle(new CustomerImportCommand(csv, false), TestContext.Current.CancellationToken);
        return imported.IsSuccess && imported.Value.SuccessCount == 1
            ? scenario
            : throw new InvalidOperationException("The initial import did not store the customer.");
    }

    /// <summary>Creates a handler that reads customers through a decorator of the store.</summary>
    public static CustomerImportHandlerScenario Reading(Func<FakeCustomerStore, ICustomerStore> wrapStore)
    {
        var store = new FakeCustomerStore();
        return new(store, wrapStore(store));
    }
}
