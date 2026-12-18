using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Application.Staff;

/// <summary>
/// Reads the active approvers at decision time: active members whose role can approve. On first use of an empty directory it
/// stages the acting Admin as the initial member, so a fresh installation counts one; the caller's unit of work saves it with the
/// decision. Operators and Readers never count, so a company with one Admin needs no second person however many others it lists.
/// </summary>
/// <param name="store">The staff directory.</param>
/// <param name="clock">The clock that stamps the initial registration.</param>
public sealed class StaffingReader(IStaffDirectoryStore store, TimeProvider clock)
{
    /// <summary>The display name given to an initial member created by a decision rather than by the staff page.</summary>
    public const string InitialDisplayName = "Administrator";

    /// <summary>Returns the active staff a control must use, creating the initial member on first use.</summary>
    /// <param name="actorId">The authenticated subject making the decision.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The active staff at decision time.</returns>
    public async Task<ActiveStaff> ForDecision(string actorId, CancellationToken ct) => await Read(actorId, InitialDisplayName, ct);

    /// <summary>Returns the active staff, creating the initial member with the given display name on first use.</summary>
    /// <param name="actorId">The authenticated subject.</param>
    /// <param name="displayName">The display name for an initial member.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The active staff.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the authenticated subject cannot form a directory entry.</exception>
    internal async Task<ActiveStaff> Read(string actorId, string displayName, CancellationToken ct)
    {
        if (await store.GetDirectory(ct) is not null)
        {
            return ActiveStaff.Of(await store.GetActiveApproverSubjects(ct));
        }

        var initial = StaffMember.RegisterInitial(actorId, displayName, clock.GetUtcNow());
        if (initial.IsFailure)
        {
            throw new InvalidOperationException("The authenticated subject cannot become the initial staff member.");
        }

        store.Add(StaffDirectory.Create());
        store.Add(initial.Value);
        return ActiveStaff.Of([actorId]);
    }
}
