using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Customers.Import;
using ViajantesTurismo.Admin.Application.Import;
using ViajantesTurismo.Admin.Infrastructure;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Customers.Import;

/// <summary>Runs the import handler the way the Admin pipeline does when its save violates a unique rule.</summary>
internal static class CustomerImportPipeline
{
    /// <summary>Wraps the handler in the behavior that answers a violated unique rule.</summary>
    /// <param name="handler">The import handler.</param>
    /// <returns>The wrapped handler.</returns>
    public static Func<CustomerImportCommand, CancellationToken, ValueTask<Result<ImportResult>>> Around(CustomerImportCommandHandler handler)
    {
        var map = new UniqueRuleMap();
        AdminUniqueRules.Map(map);
        var behavior = new AdminUniqueViolationBehavior<CustomerImportCommand, Result<ImportResult>>(map);
        return (command, ct) => behavior.Handle(command, () => handler.Handle(command, ct), ct);
    }
}
