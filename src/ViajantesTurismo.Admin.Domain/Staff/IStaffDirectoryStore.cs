namespace ViajantesTurismo.Admin.Domain.Staff;

/// <summary>Stores the staff directory that defines the company's active staff.</summary>
public interface IStaffDirectoryStore
{
    /// <summary>Returns whether any member, active or not, was ever registered.</summary>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns><see langword="true" /> when the directory is not empty.</returns>
    Task<bool> HasMembers(CancellationToken ct);

    /// <summary>Returns the subjects of every active member.</summary>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The active subjects.</returns>
    Task<IReadOnlyList<string>> GetActiveSubjectIds(CancellationToken ct);

    /// <summary>Loads a member for a change.</summary>
    /// <param name="id">The member identifier.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The member, or <see langword="null" /> when unknown.</returns>
    Task<StaffMember?> GetById(Guid id, CancellationToken ct);

    /// <summary>Finds the member registered for a subject, active or not.</summary>
    /// <param name="subjectId">The authenticated opaque subject.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The member, or <see langword="null" /> when the subject is not registered.</returns>
    Task<StaffMember?> FindBySubject(string subjectId, CancellationToken ct);

    /// <summary>Stages a new member.</summary>
    /// <param name="member">The member to add.</param>
    void Add(StaffMember member);
}
