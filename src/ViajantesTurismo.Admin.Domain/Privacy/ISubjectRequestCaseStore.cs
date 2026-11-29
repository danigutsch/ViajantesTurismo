namespace ViajantesTurismo.Admin.Domain.Privacy;

/// <summary>Stores data-subject request cases.</summary>
public interface ISubjectRequestCaseStore
{
    /// <summary>Stages a new case.</summary>
    /// <param name="subjectCase">The case to add.</param>
    void Add(SubjectRequestCase subjectCase);

    /// <summary>Loads a case for a change.</summary>
    /// <param name="id">The case identifier.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The case, or <see langword="null" /> when unknown.</returns>
    Task<SubjectRequestCase?> GetById(Guid id, CancellationToken ct);
}
