using SharedKernel.Domain;

namespace ViajantesTurismo.Admin.Domain.Staff;

/// <summary>
/// The company's active staff at decision time. Controls that need a second, distinct person apply only when two or more
/// members are active now; with one, the sole member proceeds alone and the decision records the count it used. Earlier staffing
/// never matters: a request made while two or more members were active needs no second person once only one is active.
/// </summary>
public sealed class ActiveStaff : ValueObject
{
    private readonly HashSet<string> _subjects;

    private ActiveStaff(HashSet<string> subjects)
    {
        _subjects = subjects;
    }

    /// <summary>Gets the number of distinct active members.</summary>
    public int Count => _subjects.Count;

    /// <summary>Gets whether a second, distinct active member must take part in a two-person control.</summary>
    public bool RequiresSecondPerson => Count >= 2;

    /// <summary>Creates the snapshot from the active members' subjects.</summary>
    /// <param name="activeSubjectIds">The authenticated opaque subjects of the active members.</param>
    /// <returns>The snapshot.</returns>
    public static ActiveStaff Of(IEnumerable<string> activeSubjectIds)
    {
        ArgumentNullException.ThrowIfNull(activeSubjectIds);

        return new ActiveStaff(activeSubjectIds.Where(subject => !string.IsNullOrWhiteSpace(subject)).ToHashSet(StringComparer.Ordinal));
    }

    /// <summary>Returns whether a subject is an active member.</summary>
    /// <param name="subjectId">The authenticated opaque subject.</param>
    /// <returns><see langword="true" /> when the subject is active.</returns>
    public bool Includes(string? subjectId) => subjectId is not null && _subjects.Contains(subjectId);

    /// <summary>
    /// Decides a two-person control: with one active member it is always satisfied; with two or more the second actor must
    /// be a different, active member. A deactivated member never satisfies it.
    /// </summary>
    /// <param name="firstActorId">The actor who created or proposed the action.</param>
    /// <param name="secondActorId">The independent actor, or <see langword="null" /> when nobody else took part.</param>
    /// <returns><see langword="true" /> when the control is satisfied.</returns>
    public bool SatisfiesSecondPersonRule(string firstActorId, string? secondActorId) =>
        !RequiresSecondPerson || IsIndependentActiveMember(firstActorId, secondActorId);

    /// <inheritdoc />
    protected override IEnumerable<object?> GetEqualityComponents()
    {
        foreach (var subject in _subjects.Order(StringComparer.Ordinal))
        {
            yield return subject;
        }
    }

    private bool IsIndependentActiveMember(string firstActorId, string? secondActorId) =>
        secondActorId is not null && !string.Equals(firstActorId, secondActorId, StringComparison.Ordinal) && Includes(secondActorId);
}
