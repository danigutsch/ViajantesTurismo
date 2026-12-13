using SharedKernel.DispositionHold.EntityFrameworkCore;
using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Infrastructure;

/// <summary>Maps each unique rule that a command can lose a race for to the error its handler returns when it finds the same conflict first.</summary>
internal static class AdminUniqueRules
{
    /// <summary>The rule of every key in this schema whose identifier the caller sends; only a repeated create violates it.</summary>
    public const string CallerSentId = "admin.caller-sent-id";

    /// <summary>
    /// The rule of every key and unique index that only a lost race can violate, because each command looks for the other record before it
    /// saves. The caller reads the records again and decides.
    /// </summary>
    public const string LostRace = "admin.lost-race";

    /// <summary>The rule of the identifier of a tour retirement, which the caller sends and no other retirement may have.</summary>
    public const string RetirementId = "admin.tour-retirement-id";

    /// <summary>Adds the rules to the map that <see cref="AdminUniqueViolationBehavior{TRequest, TResponse}" /> reads.</summary>
    /// <param name="map">The map.</param>
    public static void Map(UniqueRuleMap map)
    {
        ArgumentNullException.ThrowIfNull(map);

        AddConflict(map, CallerSentId, CreationErrors.AlreadyCreated());
        AddConflict(map, LostRace, ConcurrencyConflictResults.Stale());
        AddConflict(map, RetirementId, TourErrors.RetirementIdAlreadyUsed());
        AddConflict(map, DispositionHoldUniqueRules.HoldId, CreationErrors.AlreadyCreated());
        AddConflict(map, CustomerSchema.EmailUniqueRule, CustomerErrors.EmailAlreadyExists());
    }

    private static void AddConflict(UniqueRuleMap map, string rule, Result conflict)
    {
        if (conflict.TryGetError(out var error))
        {
            map.AddConflict(rule, error.Code, error.Detail);
        }
    }
}
