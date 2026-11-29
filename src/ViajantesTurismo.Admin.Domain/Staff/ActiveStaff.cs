using SharedKernel.Domain;

namespace ViajantesTurismo.Admin.Domain.Staff;

/// <summary>
/// The company's active staff at decision time. Controls that need a second, distinct person apply only when two or more
/// members are active; with one, the sole member proceeds alone and the decision records the count it used. A request made
/// while two or more members were active keeps the requirement until it is decided.
/// </summary>
public sealed class ActiveStaff : ValueObject
{
    private readonly HashSet<string> _subjects;
    private readonly StaffTenure[] _tenures;

    private ActiveStaff(HashSet<string> subjects, StaffTenure[] tenures)
    {
        _subjects = subjects;
        _tenures = tenures;
    }

    /// <summary>Gets the number of distinct active members.</summary>
    public int Count => _subjects.Count;

    /// <summary>Gets whether a second, distinct active member must take part in a two-person control.</summary>
    public bool RequiresSecondPerson => Count >= 2;

    /// <summary>Creates the snapshot from the active members' subjects, without the directory's history.</summary>
    /// <param name="activeSubjectIds">The authenticated opaque subjects of the active members.</param>
    /// <returns>The snapshot.</returns>
    public static ActiveStaff Of(IEnumerable<string> activeSubjectIds)
    {
        ArgumentNullException.ThrowIfNull(activeSubjectIds);

        return new ActiveStaff(activeSubjectIds.Where(subject => !string.IsNullOrWhiteSpace(subject)).ToHashSet(StringComparer.Ordinal), []);
    }

    /// <summary>Creates the snapshot from every member's tenure, so it also knows the staffing at earlier instants.</summary>
    /// <param name="tenures">The tenures of every member, active or not.</param>
    /// <returns>The snapshot.</returns>
    public static ActiveStaff Of(IEnumerable<StaffTenure> tenures)
    {
        ArgumentNullException.ThrowIfNull(tenures);

        var known = tenures.Where(tenure => !string.IsNullOrWhiteSpace(tenure.SubjectId)).ToArray();
        return new ActiveStaff(known.Where(tenure => tenure.IsActive).Select(tenure => tenure.SubjectId).ToHashSet(StringComparer.Ordinal), known);
    }

    /// <summary>Returns whether a subject is an active member.</summary>
    /// <param name="subjectId">The authenticated opaque subject.</param>
    /// <returns><see langword="true" /> when the subject is active.</returns>
    public bool Includes(string? subjectId) => subjectId is not null && _subjects.Contains(subjectId);

    /// <summary>Returns whether two or more distinct members were active at an earlier instant.</summary>
    /// <param name="at">The UTC instant.</param>
    /// <returns><see langword="true" /> when the known tenures show two or more active members at that instant.</returns>
    public bool RequiredSecondPersonAt(DateTimeOffset at) =>
        _tenures.Where(tenure => tenure.Covers(at)).Select(tenure => tenure.SubjectId).Distinct(StringComparer.Ordinal).Take(2).Count() == 2;

    /// <summary>
    /// Decides a two-person control: with one active member it is always satisfied; with two or more the second actor must
    /// be a different, active member. A deactivated member never satisfies it.
    /// </summary>
    /// <param name="firstActorId">The actor who created or proposed the action.</param>
    /// <param name="secondActorId">The independent actor, or <see langword="null" /> when nobody else took part.</param>
    /// <returns><see langword="true" /> when the control is satisfied.</returns>
    public bool SatisfiesSecondPersonRule(string firstActorId, string? secondActorId) =>
        !RequiresSecondPerson || IsIndependentActiveMember(firstActorId, secondActorId);

    /// <summary>
    /// Decides a two-person control for an action requested earlier: the second, distinct active member is required when two
    /// or more members are active now or were active when the action was requested.
    /// </summary>
    /// <param name="firstActorId">The actor who created or proposed the action.</param>
    /// <param name="secondActorId">The independent actor, or <see langword="null" /> when nobody else took part.</param>
    /// <param name="requestedAt">The UTC instant the action was created or proposed.</param>
    /// <returns><see langword="true" /> when the control is satisfied.</returns>
    public bool SatisfiesSecondPersonRule(string firstActorId, string? secondActorId, DateTimeOffset requestedAt) =>
        !RequiresSecondPerson && !RequiredSecondPersonAt(requestedAt) || IsIndependentActiveMember(firstActorId, secondActorId);

    /// <inheritdoc />
    protected override IEnumerable<object?> GetEqualityComponents()
    {
        foreach (var subject in _subjects.Order(StringComparer.Ordinal))
        {
            yield return subject;
        }

        foreach (var tenure in _tenures.OrderBy(tenure => tenure.SubjectId, StringComparer.Ordinal).ThenBy(tenure => tenure.RegisteredAt))
        {
            yield return tenure;
        }
    }

    private bool IsIndependentActiveMember(string firstActorId, string? secondActorId) =>
        secondActorId is not null && !string.Equals(firstActorId, secondActorId, StringComparison.Ordinal) && Includes(secondActorId);
}
