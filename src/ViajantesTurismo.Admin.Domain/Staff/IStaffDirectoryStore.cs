namespace ViajantesTurismo.Admin.Domain.Staff;

/// <summary>Stores the staff directory that defines the company's active staff.</summary>
public interface IStaffDirectoryStore
{
    /// <summary>Loads the directory. Call it before any other read, so the next save fails when a member changed after the read.</summary>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The directory, or <see langword="null" /> when no member was ever registered.</returns>
    Task<StaffDirectory?> GetDirectory(CancellationToken ct);

    /// <summary>Returns the subjects of the active members whose role can approve, which are the only members that count toward two-person controls.</summary>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The authenticated opaque subjects of the active approvers.</returns>
    Task<IReadOnlyList<string>> GetActiveApproverSubjects(CancellationToken ct);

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

    /// <summary>Stages the directory together with its initial member.</summary>
    /// <param name="directory">The directory to add.</param>
    void Add(StaffDirectory directory);

    /// <summary>Stages a new member.</summary>
    /// <param name="member">The member to add.</param>
    void Add(StaffMember member);
}
